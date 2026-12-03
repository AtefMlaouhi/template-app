using System.Security.Claims;
using Egma.Technical.Authorizations;
using Egma.Technical.Configurations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Egma.Technical.Tests.Authorizations;

[Collection("Presentation configuration")]
public class AuthorizationTests
{
    [Fact]
    public async Task InitializeJwtSecurity_ConfiguresBearerAndRolePolicies()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Authority"] = "http://127.0.0.1:8084/realms/test",
            ["Auth:Audience"] = "test-api",
            ["Auth:ClientId"] = "test-client",
            ["Auth:RequireHttpsMetadata"] = "false",
            ["Auth:Roles:Reader:0"] = "read",
            ["Auth:Roles:User:0"] = "write",
            ["Auth:Roles:Admin:0"] = "admin"
        });

        builder.InitializeJwtSecurity();
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        var policies = app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        var user = policies.GetPolicy(AuthorizationPolicies.User);

        Assert.Equal("http://127.0.0.1:8084/realms/test", options.Authority);
        Assert.Equal("test-api", options.Audience);
        Assert.False(options.RequireHttpsMetadata);
        Assert.False(options.MapInboundClaims);
        Assert.Equal("roles", options.TokenValidationParameters.RoleClaimType);
        Assert.NotNull(policies.FallbackPolicy);
        Assert.Contains(policies.FallbackPolicy.Requirements.OfType<RolesAuthorizationRequirement>(), r => r.AllowedRoles.Contains("read"));
        Assert.NotNull(user);
        Assert.Contains(user.Requirements.OfType<RolesAuthorizationRequirement>(), r => r.AllowedRoles.Contains("write"));
        Assert.IsType<TracingAuthorizationService>(app.Services.GetRequiredService<IAuthorizationService>());
    }

    [Fact]
    public async Task InitializeJwtSecurity_WithoutAuthSection_ConfiguresDefaultBearerOptions()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.InitializeJwtSecurity();
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        Assert.Equal(string.Empty, options.Authority);
        Assert.Equal(string.Empty, options.Audience);
    }

    [Fact]
    public void ConfigureAuthorizationOptions_WithoutMinimumPolicy_LeavesFallbackUnset()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var options = new AuthorizationOptions();

        Authorization.ConfigureAuthorizationOptions(options, services.GetRequiredService<ILoggerFactory>(),
        [
            new PolicyConfigParam { Name = "Admin", Value = "Policy.Admin", Roles = ["admin"] }
        ]);

        Assert.Null(options.FallbackPolicy);
        Assert.Contains(
            options.GetPolicy("Policy.Admin")!.Requirements.OfType<RolesAuthorizationRequirement>(),
            requirement => requirement.AllowedRoles.Contains("admin"));
    }

    [Fact]
    public void ConfigureAuthorizationOptions_RejectsMultipleMinimumPolicies()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var options = new AuthorizationOptions();

        Assert.Throws<InvalidOperationException>(() => Authorization.ConfigureAuthorizationOptions(
            options,
            services.GetRequiredService<ILoggerFactory>(),
            [
                new PolicyConfigParam { Name = "Reader", Value = "Policy.Reader", Roles = ["read"], IsMinimumPolicy = true },
                new PolicyConfigParam { Name = "Admin", Value = "Policy.Admin", Roles = ["admin"], IsMinimumPolicy = true }
            ]));
    }

    [Fact]
    public void InitPolicyConfig_MapsConstantNamesValuesAndMinimumPolicyAttribute()
    {
        var policies = Authorization.InitPolicyConfig(typeof(TestAuthorizationPolicies)).ToArray();
        var reader = Assert.Single(policies, policy => policy.Name == nameof(TestAuthorizationPolicies.Reader));
        var admin = Assert.Single(policies, policy => policy.Name == nameof(TestAuthorizationPolicies.Admin));

        Assert.Equal(TestAuthorizationPolicies.Reader, reader.Value);
        Assert.True(reader.IsMinimumPolicy);
        Assert.Equal(TestAuthorizationPolicies.Admin, admin.Value);
        Assert.False(admin.IsMinimumPolicy);
    }

    [Fact]
    public void InitPolicyConfig_ThrowsForNonStringPolicyConstants()
    {
        var exception = Assert.Throws<BadConfigurationException>(
            () => Authorization.InitPolicyConfig(typeof(InvalidAuthorizationPolicies)).ToArray());

        Assert.Contains(nameof(InvalidAuthorizationPolicies.Invalid), exception.Message);
    }

    [Theory]
    [InlineData("read", true, true, false, false)]
    [InlineData("write", true, false, true, false)]
    [InlineData("admin", true, false, false, true)]
    [InlineData("unknown", true, false, false, false)]
    [InlineData("read", false, false, false, false)]
    public async Task RolePolicies_RequireAuthenticationAndConfiguredRole(
        string role, bool authenticated, bool reader, bool user, bool admin)
    {
        var builder = CreateBuilderWithRoles();
        builder.InitializeJwtSecurity();
        await using var app = builder.Build();
        var authorization = app.Services.GetRequiredService<IAuthorizationService>();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(AuthClaimTypes.Role, role)], authenticated ? "Bearer" : null, ClaimTypes.Name, AuthClaimTypes.Role));

        Assert.Equal(reader, (await authorization.AuthorizeAsync(principal, null, AuthorizationPolicies.Reader)).Succeeded);
        Assert.Equal(user, (await authorization.AuthorizeAsync(principal, null, AuthorizationPolicies.User)).Succeeded);
        Assert.Equal(admin, (await authorization.AuthorizeAsync(principal, null, AuthorizationPolicies.Admin)).Succeeded);
        var fallback = await app.Services.GetRequiredService<IAuthorizationPolicyProvider>().GetFallbackPolicyAsync();
        Assert.NotNull(fallback);
        Assert.Equal(reader, (await authorization.AuthorizeAsync(principal, null, fallback)).Succeeded);
    }

    [Fact]
    public async Task MissingRoles_AreRejectedWhenPoliciesAreResolved()
    {
        var builder = CreateBuilderWithRoles(includeUser: false);
        builder.InitializeJwtSecurity();
        await using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value);

        Assert.Contains("At least one role", exception.Message);
    }

    [Fact]
    public async Task MissingRequiredAuthSettings_FailOptionsValidation()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.InitializeJwtSecurity();
        await using var app = builder.Build();

        var exception = Assert.Throws<OptionsValidationException>(
            () => app.Services.GetRequiredService<IOptions<AuthOptions>>().Value);

        Assert.Contains(exception.Failures, failure => failure.Contains(nameof(AuthOptions.Authority)));
        Assert.Contains(exception.Failures, failure => failure.Contains(nameof(AuthOptions.Audience)));
        Assert.Contains(exception.Failures, failure => failure.Contains(nameof(AuthOptions.ClientId)));
    }

    [Fact]
    public async Task ConfiguredBearerEvents_NormalizeClaimsUsingConfiguredIdentityProviderOptions()
    {
        var builder = CreateBuilderWithRoles();
        builder.Configuration["Auth:UserIdClaimType"] = "employee_id";
        builder.Configuration["Auth:NameClaimType"] = "full_name";
        builder.Configuration["Auth:RolesClientIds:0"] = "custom-client";
        builder.InitializeJwtSecurity();
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("employee_id", "employee-42"),
            new Claim("resource_access", """{"custom-client":{"roles":["read"]},"test-client":{"roles":["admin"]}}""")
        ], "Bearer"));
        var context = new TokenValidatedContext(
            new DefaultHttpContext { RequestServices = app.Services },
            new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler)),
            options) { Principal = principal };

        await options.Events.TokenValidated(context);

        Assert.Equal("full_name", options.TokenValidationParameters.NameClaimType);
        Assert.Equal("employee-42", principal.FindFirst(AuthClaimTypes.UserId)?.Value);
        Assert.Equal("read", Assert.Single(principal.FindAll(AuthClaimTypes.Role)).Value);
    }

    private static WebApplicationBuilder CreateBuilderWithRoles(bool includeUser = true)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        var settings = new Dictionary<string, string?>
        {
            ["Auth:Authority"] = "https://identity.example/realm",
            ["Auth:Audience"] = "test-api",
            ["Auth:ClientId"] = "test-client",
            ["Auth:Roles:Reader:0"] = "read",
            ["Auth:Roles:Admin:0"] = "admin"
        };
        if (includeUser)
            settings["Auth:Roles:User:0"] = "write";
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }

    private static class TestAuthorizationPolicies
    {
        [PolicyConfig(IsMinimumPolicy = true)]
        public const string Reader = "Policy.Reader";

        public const string Admin = "Policy.Admin";
    }

    private static class InvalidAuthorizationPolicies
    {
        public const int Invalid = 42;
    }
}
