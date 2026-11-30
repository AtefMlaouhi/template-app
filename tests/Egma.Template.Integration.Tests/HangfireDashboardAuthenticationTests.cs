using System.Net;
using Egma.Template.Api.Extensions;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Egma.Template.Integration.Tests;

public sealed class HangfireDashboardAuthenticationTests
{
    [Theory]
    [InlineData("Development", "/hangfire")]
    [InlineData("Localhost", "/hangfire/jobs/enqueued")]
    [InlineData("Production", "/hangfire")]
    [InlineData("Production", "/hangfire/jobs/enqueued")]
    [InlineData("Staging", "/hangfire")]
    [InlineData("Staging", "/hangfire/jobs/enqueued")]
    public async Task Dashboard_WithoutSession_RedirectsToLogin(string environment, string path)
    {
        var builder = CreateBuilder(environment);
        builder.Services.AddHangfire(configuration => configuration.UseStorage(new UnusedJobStorage()));
        builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser().RequireRole("ApiUser").Build());

        await using var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseBackgroundJobs();
        await app.StartAsync();

        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(app.Urls.Single()) };
            using var response = await client.GetAsync(path);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/hangfire/login", response.Headers.Location!.OriginalString);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Localhost")]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Dashboard_RequiresAuthentication_InEveryEnvironment(string environment)
    {
        var builder = CreateBuilder(environment);
        builder.Services.AddHangfire(configuration => configuration.UseStorage(new UnusedJobStorage()));
        await using var app = builder.Build();
        app.UseBackgroundJobs();

        var dashboard = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.Parameters.Any(parameter => parameter.IsCatchAll));

        Assert.Null(dashboard.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Contains(dashboard.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            metadata => metadata.Policy == HangfireExtensions.DashboardPolicy);
    }

    [Fact]
    public async Task Authentication_UsesDedicatedSecureCookie_AndPreservesBearerDefault()
    {
        var builder = CreateBuilder("Production");
        await using var provider = builder.Services.BuildServiceProvider();
        var authentication = provider.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        var cookies = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(HangfireExtensions.CookieScheme);
        var policy = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(HangfireExtensions.DashboardPolicy);

        Assert.Equal(JwtBearerDefaults.AuthenticationScheme, authentication.DefaultScheme);
        Assert.Equal(".Standard.Hangfire", cookies.Cookie.Name);
        Assert.True(cookies.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, cookies.Cookie.SecurePolicy);
        Assert.Equal("/hangfire/login", cookies.LoginPath.Value);
        Assert.NotNull(policy);
        Assert.Equal([HangfireExtensions.CookieScheme], policy.AuthenticationSchemes);
        Assert.Contains(policy.Requirements, requirement => requirement is DenyAnonymousAuthorizationRequirement);
    }

    [Theory]
    [InlineData("Development", CookieSecurePolicy.SameAsRequest)]
    [InlineData("Localhost", CookieSecurePolicy.SameAsRequest)]
    [InlineData("Production", CookieSecurePolicy.Always)]
    public async Task Cookies_AreSecureOutsideLocalEnvironments(string environment, CookieSecurePolicy expected)
    {
        await using var provider = CreateBuilder(environment).Services.BuildServiceProvider();
        var cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(HangfireExtensions.CookieScheme).Cookie;
        var oidc = provider.GetRequiredService<IOptionsMonitor<Microsoft.AspNetCore.Authentication.OpenIdConnect.OpenIdConnectOptions>>()
            .Get(HangfireExtensions.OpenIdConnectScheme);

        Assert.Equal(expected, cookie.SecurePolicy);
        Assert.Equal(expected, oidc.CorrelationCookie.SecurePolicy);
        Assert.Equal(expected, oidc.NonceCookie.SecurePolicy);
    }

    private static WebApplicationBuilder CreateBuilder(string environment)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Authority"] = "http://localhost:8084/realms/test",
            ["Auth:Audience"] = "api://gems",
            ["Auth:ClientId"] = "test-client",
            ["Auth:RequireHttpsMetadata"] = "false"
        });
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.AddBackgroundJobDashboardAuthentication();
        return builder;
    }

    internal sealed class UnusedJobStorage : JobStorage
    {
        public override IStorageConnection GetConnection() => throw new NotSupportedException();
        public override IMonitoringApi GetMonitoringApi() => throw new NotSupportedException();
    }
}