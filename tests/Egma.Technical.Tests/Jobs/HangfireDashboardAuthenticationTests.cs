using System.Net;
using System.Diagnostics;
using System.Security.Claims;
using Egma.Technical.Jobs;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using OidcAuthenticationFailedContext = Microsoft.AspNetCore.Authentication.OpenIdConnect.AuthenticationFailedContext;
using OidcMessageReceivedContext = Microsoft.AspNetCore.Authentication.OpenIdConnect.MessageReceivedContext;
using OidcTokenValidatedContext = Microsoft.AspNetCore.Authentication.OpenIdConnect.TokenValidatedContext;

namespace Egma.Technical.Tests.Jobs;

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
            Assert.StartsWith("http://localhost:8084/realms/test/authorize", response.Headers.Location!.AbsoluteUri);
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
            metadata => metadata.Policy == HangfireDashboardExtensions.DashboardPolicy);
        Assert.DoesNotContain(((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>(), endpoint => endpoint.RoutePattern.RawText == "/hangfire/login");
    }

    [Fact]
    public async Task Authentication_UsesDedicatedSecureCookie_AndPreservesBearerDefault()
    {
        var builder = CreateBuilder("Production");
        await using var provider = builder.Services.BuildServiceProvider();
        var authentication = provider.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        var cookies = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(HangfireDashboardExtensions.CookieScheme);
        var policy = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(HangfireDashboardExtensions.DashboardPolicy);

        Assert.Equal(JwtBearerDefaults.AuthenticationScheme, authentication.DefaultScheme);
        Assert.Equal(".Standard.Hangfire", cookies.Cookie.Name);
        Assert.True(cookies.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, cookies.Cookie.SecurePolicy);
        Assert.Equal(HangfireDashboardExtensions.OpenIdConnectScheme, cookies.ForwardChallenge);
        Assert.NotNull(policy);
        Assert.Equal([HangfireDashboardExtensions.CookieScheme], policy.AuthenticationSchemes);
        Assert.Contains(policy.Requirements, requirement => requirement is DenyAnonymousAuthorizationRequirement);
    }

    [Theory]
    [InlineData("Development", CookieSecurePolicy.SameAsRequest)]
    [InlineData("Localhost", CookieSecurePolicy.SameAsRequest)]
    [InlineData("Production", CookieSecurePolicy.Always)]
    public async Task Cookies_AreSecureOutsideLocalEnvironments(string environment, CookieSecurePolicy expected)
    {
        await using var provider = CreateBuilder(environment).Services.BuildServiceProvider();
        var cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(HangfireDashboardExtensions.CookieScheme).Cookie;
        var oidc = provider.GetRequiredService<IOptionsMonitor<Microsoft.AspNetCore.Authentication.OpenIdConnect.OpenIdConnectOptions>>()
            .Get(HangfireDashboardExtensions.OpenIdConnectScheme);

        Assert.Equal(expected, cookie.SecurePolicy);
        Assert.Equal(expected, oidc.CorrelationCookie.SecurePolicy);
        Assert.Equal(expected, oidc.NonceCookie.SecurePolicy);
    }

    [Fact]
    public async Task DashboardAuthentication_RegistersCookieWithoutAuthSection()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.AddBackgroundJobDashboardAuthentication();
        await using var provider = builder.Services.BuildServiceProvider();
        var cookie = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(HangfireDashboardExtensions.CookieScheme);
        Assert.Equal(HangfireDashboardExtensions.OpenIdConnectScheme, cookie.ForwardChallenge);
    }

    [Fact]
    public async Task AuthenticationEvents_RecordOidcAndCookieOutcomes()
    {
        await using var provider = CreateBuilder("Development").Services.BuildServiceProvider();
        var cookies = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(HangfireDashboardExtensions.CookieScheme);
        var oidc = provider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(HangfireDashboardExtensions.OpenIdConnectScheme);
        var cookieScheme = new AuthenticationScheme(HangfireDashboardExtensions.CookieScheme, null, typeof(CookieAuthenticationHandler));
        var oidcScheme = new AuthenticationScheme(HangfireDashboardExtensions.OpenIdConnectScheme, null, typeof(OpenIdConnectHandler));
        var http = new DefaultHttpContext { RequestServices = provider };
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("userid", "user")], "test"));
        http.User = principal;
        var properties = new AuthenticationProperties();
        var activities = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Egma.Template.IdentityProvider" or "Egma.Template.Authorization",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (Equals(activity.GetTagItem("auth.scheme"), cookieScheme.Name)
                    || Equals(activity.GetTagItem("auth.scheme"), oidcScheme.Name))
                    lock (activities) activities.Add(activity);
            }
        };
        ActivitySource.AddActivityListener(listener);

        await cookies.Events.ValidatePrincipal(new CookieValidatePrincipalContext(http, cookieScheme, cookies,
            new AuthenticationTicket(principal, properties, cookieScheme.Name)));
        await cookies.Events.RedirectToAccessDenied(new RedirectContext<CookieAuthenticationOptions>(http, cookieScheme, cookies, properties, "/denied"));
        Assert.Equal(StatusCodes.Status403Forbidden, http.Response.StatusCode);

        await oidc.Events.RedirectToIdentityProvider(new RedirectContext(http, oidcScheme, oidc, properties));
        await oidc.Events.MessageReceived(new OidcMessageReceivedContext(http, oidcScheme, oidc, properties));
        await oidc.Events.AuthorizationCodeReceived(new AuthorizationCodeReceivedContext(http, oidcScheme, oidc, properties));
        await oidc.Events.TokenValidated(new OidcTokenValidatedContext(http, oidcScheme, oidc, principal, properties));
        await oidc.Events.AuthenticationFailed(new OidcAuthenticationFailedContext(http, oidcScheme, oidc) { Exception = new InvalidOperationException("failed") });
        await oidc.Events.RemoteFailure(new RemoteFailureContext(http, oidcScheme, oidc, new InvalidOperationException("failed")));
        await oidc.Events.RemoteFailure(new RemoteFailureContext(http, oidcScheme, oidc, null!));
        await oidc.Events.RedirectToIdentityProviderForSignOut(new RedirectContext(http, oidcScheme, oidc, properties));

        Assert.Contains(activities, a => a.OperationName == "idp authorize-redirect");
        Assert.Contains(activities, a => a.OperationName == "idp authorization-code");
        Assert.Contains(activities, a => a.OperationName == "idp callback" && a.Status == ActivityStatusCode.Error);
        Assert.Contains(activities, a => a.OperationName == "idp signout-redirect");
        Assert.Contains(activities, a => Equals(a.GetTagItem("auth.outcome"), "forbidden"));
        Assert.Contains(activities, a => Equals(a.GetTagItem("auth.outcome"), "failed"));
    }

    private static WebApplicationBuilder CreateBuilder(string environment)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Authority"] = "http://localhost:8084/realms/test",
            ["Auth:Audience"] = "api://gems",
            ["Auth:ClientId"] = "test-client",
            ["Auth:NameClaimType"] = "preferred_username",
            ["Auth:RequireHttpsMetadata"] = "false"
        });
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.AddBackgroundJobDashboardAuthentication();
        builder.Services.Configure<OpenIdConnectOptions>(HangfireDashboardExtensions.OpenIdConnectScheme, options =>
            options.Configuration = new OpenIdConnectConfiguration
            {
                AuthorizationEndpoint = "http://localhost:8084/realms/test/authorize",
                TokenEndpoint = "http://localhost:8084/realms/test/token"
            });
        return builder;
    }

    internal sealed class UnusedJobStorage : JobStorage
    {
        public override IStorageConnection GetConnection() => throw new NotSupportedException();
        public override IMonitoringApi GetMonitoringApi() => throw new NotSupportedException();
    }
}