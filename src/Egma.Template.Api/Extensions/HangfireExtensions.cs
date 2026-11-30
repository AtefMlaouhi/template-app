using Egma.Template.Infrastructure.Jobs;
using Hangfire;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Egma.Template.Infrastructure.Configurations;

namespace Egma.Template.Api.Extensions;

[ExcludeFromCodeCoverage]
internal static class HangfireExtensions
{
    internal const string DashboardPolicy = "HangfireDashboard";
    internal const string CookieScheme = "HangfireCookie";
    internal const string OpenIdConnectScheme = "HangfireOpenIdConnect";

    internal static void AddBackgroundJobDashboardAuthentication(this WebApplicationBuilder builder)
    {
        var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        var cookieSecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsLocalhostDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        builder.Services.AddAuthentication()
            .AddCookie(CookieScheme, cookie =>
            {
                cookie.Cookie.Name = ".Standard.Hangfire";
                cookie.Cookie.HttpOnly = true;
                cookie.Cookie.SecurePolicy = cookieSecurePolicy;
                cookie.LoginPath = "/hangfire/login";
                cookie.Events.OnRedirectToLogin = context =>
                {
                    context.Response.Redirect(context.RedirectUri);
                    return Task.CompletedTask;
                };
                cookie.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(OpenIdConnectScheme, options =>
            {
                options.SignInScheme = CookieScheme;
                options.Authority = authOptions.Authority;
                options.ClientId = authOptions.ClientId;
                options.ClientSecret = authOptions.ClientSecret;
                options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata;
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = authOptions.NameClaimType;
                options.CorrelationCookie.SecurePolicy = cookieSecurePolicy;
                options.NonceCookie.SecurePolicy = cookieSecurePolicy;
                if (cookieSecurePolicy != CookieSecurePolicy.Always)
                {
                    // Keycloak and the API are both on localhost (same site): Lax is enough and, unlike None, allowed without Secure.
                    options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                    options.NonceCookie.SameSite = SameSiteMode.Lax;
                }
                options.CallbackPath = "/hangfire/signin-oidc";
                options.SignedOutCallbackPath = "/hangfire/signout-callback-oidc";
                options.RemoteSignOutPath = "/hangfire/signout-oidc";
            });

        builder.Services.AddAuthorization(options => options.AddPolicy(DashboardPolicy, policy =>
            policy.AddAuthenticationSchemes(CookieScheme).RequireAuthenticatedUser()));
    }

    internal static void UseBackgroundJobs(this WebApplication app)
    {
        app.MapGet("/hangfire/login", () => Results.Challenge(
            new AuthenticationProperties { RedirectUri = "/hangfire" },
            [OpenIdConnectScheme])).AllowAnonymous();

        // Authentication is required in every environment (Keycloak login through /hangfire/login).
        app.MapHangfireDashboard("/hangfire", new DashboardOptions { Authorization = [] })
            .RequireAuthorization(DashboardPolicy);
    }

    /// <summary>Recurring jobs of the application (registered once the Hangfire storage is configured).</summary>
    internal static void UseRecurringJobs(this WebApplication app)
    {
        app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<PurgeDeletedItemsJob>(
            PurgeDeletedItemsJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            Cron.Daily(2));
    }
}