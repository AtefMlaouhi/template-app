using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace Egma.Template.Infrastructure.Authorizations;

using Configurations;

[ExcludeFromCodeCoverage]
public class BadConfigurationException(string? message) : Exception(message);

[ExcludeFromCodeCoverage]
public static partial class Authorization
{
    private static IEnumerable<PolicyConfigParam> _policyConfigParams;
    private const string ConfigurationLocation = AuthOptions.SectionName + ":" + nameof(AuthOptions.Roles);

    public static void InitializeJwtSecurity(this WebApplicationBuilder builder)
    {
        builder.AddAppAuthentication();
        builder.AddAppAuthorization();
    }


    private static void AddAppAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<AuthOptions>()
            .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.Authority = authOptions.Authority;
                    options.Audience = authOptions.Audience;
                    options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata;
                    // Discovery and JWKS calls to the identity provider are traced as "idp {operation}" spans.
                    options.BackchannelHttpHandler = IdentityProviderTelemetry.CreateBackchannelHandler(authOptions.Authority);
                    // Keep the raw OIDC claim names (sub, roles, resource_access...) instead of the legacy WS-Federation URIs.
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters.NameClaimType = authOptions.NameClaimType;
                    options.TokenValidationParameters.RoleClaimType = AuthClaimTypes.Role;
                    options.Events = JwtBearerEvents(authOptions);
                });
    }

    private static void AddAppAuthorization(this WebApplicationBuilder builder)
    {
        _policyConfigParams = InitPolicyConfig(typeof(AuthorizationPolicies));
        _policyConfigParams = MapRoles(builder.Configuration);

        builder.Services.AddAuthorization();
        builder.Services.Decorate<IAuthorizationService, TracingAuthorizationService>();
        builder.Services.AddOptions<AuthorizationOptions>().Configure<ILoggerFactory>((options, loggerFactory) =>
        {
            var logger = loggerFactory.CreateLogger(typeof(Authorization));
            foreach (var data in _policyConfigParams)
            {
                LogAddingPolicy(logger, data.ToString());
                options.AddPolicy(
                    data.Value,
                    policy => policy.RequireAuthenticatedUser().RequireRole(data.Roles));
            }

            var minimumPolicyConfig = _policyConfigParams.SingleOrDefault(x => x.IsMinimumPolicy);
            if (minimumPolicyConfig is not null)
            {
                var policy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .RequireRole(minimumPolicyConfig.Roles)
                    .Build();

                options.FallbackPolicy = policy;
                LogDefaultPolicy(logger, minimumPolicyConfig.Name);
            }
            else
            {
                LogNoDefaultPolicy(logger);
            }
        });
    }

    private static IEnumerable<PolicyConfigParam> InitPolicyConfig(Type authorizationPoliciesType)
        => [.. authorizationPoliciesType.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Select(x => new PolicyConfigParam
            {
                Name = x.Name,
                Value = x.GetRawConstantValue() as string ?? throw new BadConfigurationException($"Configuration key is null [{x.Name}]"),
                IsMinimumPolicy = x.GetCustomAttribute<PolicyConfigAttribute>()?.IsMinimumPolicy ?? false
            })];

    private static IEnumerable<PolicyConfigParam> MapRoles(ConfigurationManager configuration)
        => [.. _policyConfigParams.Select(
                    item =>
                    {
                        item.Roles = configuration.GetSection($"{ConfigurationLocation}:{item.Name}").Get<string[]>() ?? Array.Empty<string>();
                        return item;
                    }
                )];

    internal static JwtBearerEvents JwtBearerEvents(AuthOptions authOptions)
        => new()
        {
            OnMessageReceived = context =>
            {
                AuthorizationTelemetry.MarkAuthenticationStarted(context.HttpContext);
                return Task.CompletedTask;
            },

            OnChallenge = context =>
            {
                // No token, or an invalid one (the failure itself is traced by OnAuthenticationFailed).
                if (context.AuthenticateFailure is null)
                    AuthorizationTelemetry.RecordAuthentication(context.HttpContext, context.Scheme.Name, "challenge",
                        failureType: context.Error ?? "MissingToken", failureReason: context.ErrorDescription ?? "No bearer token was provided.");
                return Task.CompletedTask;
            },

            OnAuthenticationFailed = context =>
            {
                AuthorizationTelemetry.RecordAuthentication(context.HttpContext, context.Scheme.Name, "failed",
                    failureType: context.Exception.GetType().Name, failureReason: context.Exception.Message);
                // Reason only (no stack trace): failed tokens are frequent and expected (expired, wrong audience...).
                LogAuthenticationFailed(GetLogger(context.HttpContext), context.Scheme.Name, context.Request.Path.Value,
                    context.Exception.GetType().Name, context.Exception.Message);
                return Task.CompletedTask;
            },

            OnForbidden = context =>
            {
                AuthorizationTelemetry.RecordAuthentication(context.HttpContext, context.Scheme.Name, "forbidden", context.HttpContext.User,
                    failureType: "Forbidden", failureReason: "The authenticated user does not satisfy the endpoint policy.");
                LogForbidden(GetLogger(context.HttpContext), context.Scheme.Name, context.Request.Path.Value,
                    GetUserId(context.Principal) ?? GetUserId(context.HttpContext.User));
                return Task.CompletedTask;
            },

            OnTokenValidated = context =>
            {
                if (context.Principal?.Identity is ClaimsIdentity identity)
                {
                    IdentityProviderClaims.Normalize(identity, authOptions);
                }

                AuthorizationTelemetry.RecordAuthentication(context.HttpContext, context.Scheme.Name, "succeeded", context.Principal);

                var logger = GetLogger(context.HttpContext);
                var claimsCount = context.Principal?.Claims.Count() ?? 0;
                if (claimsCount == 0)
                {
                    LogTokenValidatedWithoutClaims(logger, context.Scheme.Name, context.Request.Path.Value);
                }
                else
                {
                    LogTokenValidated(logger, context.Scheme.Name, GetUserId(context.Principal), claimsCount);
                }

                return Task.CompletedTask;
            }
        };

    private static string? GetUserId(ClaimsPrincipal? principal) => principal?.FindFirst(AuthClaimTypes.UserId)?.Value;

    private static ILogger GetLogger(Microsoft.AspNetCore.Http.HttpContext httpContext)
        => httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Authorization));

    [LoggerMessage(EventId = 4000, Level = LogLevel.Information, Message = "Add policy {Value}")]
    private static partial void LogAddingPolicy(ILogger logger, string value);

    [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Add default policy {Value}")]
    private static partial void LogDefaultPolicy(ILogger logger, string value);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Warning, Message = "No default policy declared inside AuthorizationPolicies [PolicyConfig(IsMinimumPolicy = true)]")]
    private static partial void LogNoDefaultPolicy(ILogger logger);

    [LoggerMessage(EventId = 4005, Level = LogLevel.Warning, Message = "Authentication failed for scheme {AuthenticationScheme} on {RequestPath}: {FailureType} - {FailureReason}")]
    private static partial void LogAuthenticationFailed(ILogger logger, string authenticationScheme, string? requestPath, string failureType, string failureReason);

    [LoggerMessage(EventId = 4006, Level = LogLevel.Warning, Message = "Access forbidden for user {UserId} (scheme {AuthenticationScheme}) on {RequestPath}")]
    private static partial void LogForbidden(ILogger logger, string authenticationScheme, string? requestPath, string? userId);

    [LoggerMessage(EventId = 4007, Level = LogLevel.Debug, Message = "Token validated for user {UserId} (scheme {AuthenticationScheme}, {ClaimsCount} claims)")]
    private static partial void LogTokenValidated(ILogger logger, string authenticationScheme, string? userId, int claimsCount);

    [LoggerMessage(EventId = 4008, Level = LogLevel.Warning, Message = "Token validated without any claim (scheme {AuthenticationScheme}) on {RequestPath}")]
    private static partial void LogTokenValidatedWithoutClaims(ILogger logger, string authenticationScheme, string? requestPath);
}
