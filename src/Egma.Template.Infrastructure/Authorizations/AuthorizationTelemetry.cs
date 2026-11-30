using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Egma.Template.Infrastructure.Authorizations;

using Configurations;

/// <summary>
/// Traces and metrics of authentication (JWT) and authorization decisions. The source and the meter are registered in the
/// OpenTelemetry pipeline, so they reach every configured exporter (OTLP: SigNoz/Jaeger/Aspire, Zipkin, Prometheus).
/// </summary>
public static class AuthorizationTelemetry
{
    public const string SourceName = "Egma.Template.Authorization";

    internal const string AuthenticateSpan = "authenticate";
    internal const string AuthorizeSpan = "authorize";

    internal const string OutcomeTag = "auth.outcome";
    internal const string SchemeTag = "auth.scheme";
    internal const string FailureTypeTag = "auth.failure.type";
    internal const string FailureReasonTag = "auth.failure.reason";
    internal const string PoliciesTag = "authz.policies";
    internal const string RequirementsTag = "authz.requirements";
    internal const string FailedRequirementsTag = "authz.failed_requirements";
    internal const string EndpointTag = "http.route";
    internal const string UserIdTag = "enduser.id";
    internal const string UserRolesTag = "enduser.roles";
    internal const string TokenIssuerTag = "auth.token.issuer";
    internal const string TokenClientIdTag = "auth.token.client_id";
    internal const string TokenExpiresAtTag = "auth.token.expires_at";

    private const string MessageReceivedAtKey = "Egma.Authentication.StartedAt";

    internal static readonly ActivitySource Source = new(SourceName);
    private static readonly Meter Meter = new(SourceName);

    private static readonly Counter<long> AuthenticationResults = Meter.CreateCounter<long>(
        "egma.authentication.results", description: "JWT authentication results, by scheme and outcome.");

    private static readonly Histogram<double> AuthenticationDuration = Meter.CreateHistogram<double>(
        "egma.authentication.duration", unit: "ms", description: "Duration of the authentication (token reading and validation), by scheme and outcome.");

    private static readonly Counter<long> AuthorizationDecisions = Meter.CreateCounter<long>(
        "egma.authorization.decisions", description: "Authorization decisions, by policy and outcome.");

    private static readonly Histogram<double> AuthorizationDuration = Meter.CreateHistogram<double>(
        "egma.authorization.duration", unit: "ms", description: "Duration of the authorization decisions.");

    /// <summary>Remembers when token processing started, so that the authentication span has its real duration.</summary>
    public static void MarkAuthenticationStarted(HttpContext httpContext)
        => httpContext.Items[MessageReceivedAtKey] = DateTimeOffset.UtcNow;

    /// <summary>Records the outcome of the authentication as a span (child of the request span) and metrics.</summary>
    public static void RecordAuthentication(
        HttpContext httpContext, string scheme, string outcome, ClaimsPrincipal? principal = null,
        string? failureType = null, string? failureReason = null)
    {
        var now = DateTimeOffset.UtcNow;
        var startedAt = httpContext.Items.TryGetValue(MessageReceivedAtKey, out var value) && value is DateTimeOffset start
            ? start
            : now;
        var metricTags = new TagList { { SchemeTag, scheme }, { OutcomeTag, outcome } };
        AuthenticationResults.Add(1, metricTags);
        AuthenticationDuration.Record((now - startedAt).TotalMilliseconds, metricTags);

        using var activity = Source.StartActivity(AuthenticateSpan, ActivityKind.Internal, Activity.Current?.Context ?? default, startTime: startedAt);
        if (activity is null)
            return;

        activity.SetTag(SchemeTag, scheme);
        activity.SetTag(OutcomeTag, outcome);
        activity.SetTag(EndpointTag, (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? httpContext.Request.Path.Value);
        SetUser(activity, principal);
        SetToken(activity, principal);
        if (failureType is not null)
        {
            activity.SetTag(FailureTypeTag, failureType);
            activity.SetTag(FailureReasonTag, failureReason);
            activity.SetStatus(ActivityStatusCode.Error, failureReason ?? failureType);
        }
    }

    /// <summary>Non-sensitive token metadata (issuer, client, expiry): enough to diagnose a realm or client mismatch.</summary>
    private static void SetToken(Activity activity, ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return;

        activity.SetTag(TokenIssuerTag, principal.FindFirst("iss")?.Value);
        activity.SetTag(TokenClientIdTag, principal.FindFirst("azp")?.Value);
        if (long.TryParse(principal.FindFirst("exp")?.Value, out var expiresAt))
            activity.SetTag(TokenExpiresAtTag, DateTimeOffset.FromUnixTimeSeconds(expiresAt).ToString("O", System.Globalization.CultureInfo.InvariantCulture));
    }

    internal static Activity? StartAuthorization() => Source.StartActivity(AuthorizeSpan, ActivityKind.Internal);

    internal static void RecordAuthorization(Activity? activity, string policies, string outcome, double elapsedMilliseconds)
    {
        var tags = new TagList { { PoliciesTag, policies }, { OutcomeTag, outcome } };
        AuthorizationDecisions.Add(1, tags);
        AuthorizationDuration.Record(elapsedMilliseconds, tags);
    }

    internal static void SetUser(Activity activity, ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return;

        activity.SetTag(UserIdTag, principal.FindFirst(AuthClaimTypes.UserId)?.Value);
        var roles = principal.FindAll(AuthClaimTypes.Role).Select(claim => claim.Value).Distinct().ToArray();
        if (roles.Length > 0)
            activity.SetTag(UserRolesTag, string.Join(",", roles));
    }
}
