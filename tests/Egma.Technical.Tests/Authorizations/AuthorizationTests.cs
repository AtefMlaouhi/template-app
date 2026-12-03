using Egma.Technical.Authorizations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Egma.Technical.Tests.Authorizations;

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
}
