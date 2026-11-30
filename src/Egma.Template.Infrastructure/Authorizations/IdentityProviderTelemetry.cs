using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Egma.Template.Infrastructure.Authorizations;

/// <summary>
/// Traces and metrics of every call made to the identity provider (Keycloak): OIDC discovery, JWKS (signing keys),
/// token exchange, userinfo, logout... The source and the meter are registered in the OpenTelemetry pipeline, so the
/// spans reach every configured exporter (Zipkin, OTLP) and the metrics reach Prometheus/OTLP.
/// </summary>
public static class IdentityProviderTelemetry
{
    public const string SourceName = "Egma.Template.IdentityProvider";

    /// <summary>Meter published by Microsoft.IdentityModel (configuration refreshes, signature validations).</summary>
    public const string IdentityModelMeterName = "MicrosoftIdentityModel_Meter";

    public const string PeerService = "keycloak";

    internal const string OperationTag = "idp.operation";
    internal const string OutcomeTag = "idp.outcome";
    internal const string AuthorityTag = "idp.authority";
    internal const string PeerServiceTag = "peer.service";
    internal const string HttpMethodTag = "http.request.method";
    internal const string HttpStatusCodeTag = "http.response.status_code";
    internal const string ServerAddressTag = "server.address";
    internal const string ServerPortTag = "server.port";
    internal const string UrlPathTag = "url.path";
    internal const string ErrorTypeTag = "error.type";

    internal const string Discovery = "discovery";
    internal const string Jwks = "jwks";
    internal const string Token = "token";
    internal const string PushedAuthorization = "pushed-authorization";
    internal const string Introspection = "introspection";
    internal const string UserInfo = "userinfo";
    internal const string Logout = "logout";
    internal const string Other = "other";

    internal static readonly ActivitySource Source = new(SourceName);
    private static readonly Meter Meter = new(SourceName);

    private static readonly Counter<long> Requests = Meter.CreateCounter<long>(
        "egma.idp.requests", description: "Calls made to the identity provider, by operation and outcome.");

    private static readonly Histogram<double> RequestDuration = Meter.CreateHistogram<double>(
        "egma.idp.request.duration", unit: "ms", description: "Duration of the calls made to the identity provider.");

    private static readonly Counter<long> Interactions = Meter.CreateCounter<long>(
        "egma.idp.interactions", description: "Interactive OpenID Connect flow steps (redirects, callbacks, failures), by scheme, step and outcome.");

    /// <summary>
    /// Handler to plug as <c>BackchannelHttpHandler</c> of the JwtBearer / OpenIdConnect schemes,
    /// so that every back-channel call to the identity provider is traced and measured.
    /// </summary>
    public static HttpMessageHandler CreateBackchannelHandler(string authority)
        => new IdentityProviderTelemetryHandler(authority) { InnerHandler = new HttpClientHandler() };

    /// <summary>Records an interactive OpenID Connect step (redirect to login, callback, sign-out...) as a span and a metric.</summary>
    public static void RecordInteraction(string scheme, string step, string outcome, string? failureType = null, string? failureReason = null)
    {
        Interactions.Add(1,
            new KeyValuePair<string, object?>(AuthorizationTelemetry.SchemeTag, scheme),
            new KeyValuePair<string, object?>(OperationTag, step),
            new KeyValuePair<string, object?>(OutcomeTag, outcome));

        using var activity = Source.StartActivity($"idp {step}", ActivityKind.Internal);
        if (activity is null)
            return;

        activity.SetTag(PeerServiceTag, PeerService);
        activity.SetTag(AuthorizationTelemetry.SchemeTag, scheme);
        activity.SetTag(OperationTag, step);
        activity.SetTag(OutcomeTag, outcome);
        if (failureType is not null)
        {
            activity.SetTag(ErrorTypeTag, failureType);
            activity.SetStatus(ActivityStatusCode.Error, failureReason ?? failureType);
        }
    }

    internal static string ResolveOperation(Uri? requestUri)
    {
        var path = requestUri?.AbsolutePath.TrimEnd('/') ?? string.Empty;
        if (path.EndsWith("/.well-known/openid-configuration", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/.well-known/oauth-authorization-server", StringComparison.OrdinalIgnoreCase))
            return Discovery;
        if (path.EndsWith("/certs", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/jwks", StringComparison.OrdinalIgnoreCase))
            return Jwks;
        if (path.EndsWith("/par/request", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/par", StringComparison.OrdinalIgnoreCase))
            return PushedAuthorization;
        if (path.EndsWith("/token/introspect", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/introspect", StringComparison.OrdinalIgnoreCase))
            return Introspection;
        if (path.EndsWith("/token", StringComparison.OrdinalIgnoreCase))
            return Token;
        if (path.EndsWith("/userinfo", StringComparison.OrdinalIgnoreCase))
            return UserInfo;
        if (path.EndsWith("/logout", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/revoke", StringComparison.OrdinalIgnoreCase))
            return Logout;
        return Other;
    }

    internal static Activity? StartRequest(HttpRequestMessage request, string operation, string authority)
    {
        var activity = Source.StartActivity($"idp {operation}", ActivityKind.Internal);
        if (activity is null)
            return null;

        activity.SetTag(PeerServiceTag, PeerService);
        activity.SetTag(OperationTag, operation);
        activity.SetTag(AuthorityTag, authority);
        activity.SetTag(HttpMethodTag, request.Method.Method);
        if (request.RequestUri is { } uri)
        {
            activity.SetTag(ServerAddressTag, uri.Host);
            activity.SetTag(ServerPortTag, uri.Port);
            activity.SetTag(UrlPathTag, uri.AbsolutePath);
        }

        return activity;
    }

    internal static void RecordRequest(Activity? activity, string operation, string method, int? statusCode, string? errorType, double elapsedMilliseconds)
    {
        var outcome = errorType is null && statusCode is >= 200 and < 400 ? "succeeded" : "failed";
        var tags = new TagList
        {
            { OperationTag, operation },
            { OutcomeTag, outcome },
            { HttpMethodTag, method },
            { HttpStatusCodeTag, statusCode },
        };
        if (errorType is not null)
            tags.Add(ErrorTypeTag, errorType);

        Requests.Add(1, tags);
        RequestDuration.Record(elapsedMilliseconds, tags);

        if (activity is null)
            return;

        activity.SetTag(OutcomeTag, outcome);
        if (statusCode is not null)
            activity.SetTag(HttpStatusCodeTag, statusCode);
        if (outcome == "failed")
        {
            activity.SetTag(ErrorTypeTag, errorType ?? statusCode?.ToString(System.Globalization.CultureInfo.InvariantCulture));
            activity.SetStatus(ActivityStatusCode.Error, errorType ?? $"Identity provider answered {statusCode}.");
        }
    }
}

/// <summary>Wraps each back-channel call to the identity provider in an <c>idp {operation}</c> span and records its metrics.</summary>
internal sealed class IdentityProviderTelemetryHandler(string authority) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var operation = IdentityProviderTelemetry.ResolveOperation(request.RequestUri);
        using var activity = IdentityProviderTelemetry.StartRequest(request, operation, authority);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            IdentityProviderTelemetry.RecordRequest(activity, operation, request.Method.Method, (int)response.StatusCode, null,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return response;
        }
        catch (Exception exception)
        {
            activity?.AddException(exception);
            IdentityProviderTelemetry.RecordRequest(activity, operation, request.Method.Method, null, exception.GetType().Name,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }
}
