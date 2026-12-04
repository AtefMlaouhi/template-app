using Egma.Technical.Jobs;

namespace Egma.Technical.Health;

public static class HealthCheckAuthenticationExtensions
{
    public const string Policy = "HealthCheckBrowser";
    private const string Scheme = "HealthCheckBrowser";

    public static void AddHealthCheckBrowserAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication()
            .AddPolicyScheme(Scheme, null, options =>
            {
                options.ForwardAuthenticate = HangfireDashboardExtensions.CookieScheme;
                options.ForwardChallenge = HangfireDashboardExtensions.OpenIdConnectScheme;
                options.ForwardForbid = HangfireDashboardExtensions.CookieScheme;
            });
        builder.Services.AddAuthorization(options => options.AddPolicy(Policy, policy =>
            policy.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser()));
    }
}
