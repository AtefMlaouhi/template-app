using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Claims;
using Egma.Technical.Authorizations;
using Egma.Technical.Configurations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Egma.Technical.Tests.Authorizations;

/// <summary>Checks the "authenticate" spans and the authentication metrics emitted by the JwtBearer events.</summary>
public sealed class AuthenticationTelemetryTests : IDisposable
{
    // A unique scheme per test instance isolates its spans and measurements from the tests running in parallel.
    private readonly AuthenticationScheme _scheme = new($"Bearer-{Guid.NewGuid():N}", null, typeof(JwtBearerHandler));
    private readonly JwtBearerEvents _events = Authorization.JwtBearerEvents(new AuthOptions { ClientId = "egma-ui" });
    private readonly List<Activity> _activities = [];
    private readonly List<(string Instrument, Dictionary<string, object?> Tags)> _measurements = [];
    private readonly ActivityListener _activityListener;
    private readonly MeterListener _meterListener = new();

    public AuthenticationTelemetryTests()
    {
        _activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AuthorizationTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (Equals(activity.GetTagItem("auth.scheme"), _scheme.Name))
                    lock (_activities) _activities.Add(activity);
            },
        };
        ActivitySource.AddActivityListener(_activityListener);

        _meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == AuthorizationTelemetry.SourceName && instrument.Name.StartsWith("egma.authentication.", StringComparison.Ordinal))
                listener.EnableMeasurementEvents(instrument);
        };
        _meterListener.SetMeasurementEventCallback<long>((instrument, _, tags, _) => Capture(instrument, tags));
        _meterListener.SetMeasurementEventCallback<double>((instrument, _, tags, _) => Capture(instrument, tags));
        _meterListener.Start();
    }

    [Fact]
    public async Task TokenValidated_RecordsSucceededSpanUnderRequestWithUserAndTokenMetadata()
    {
        var httpContext = CreateHttpContext();
        using var request = new Activity("GET /api/quotes").Start();
        await _events.MessageReceived(new MessageReceivedContext(httpContext, _scheme, new JwtBearerOptions()));
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(AuthClaimTypes.UserId, "user-42"),
            new Claim(AuthClaimTypes.Role, "read"),
            new Claim("iss", "http://localhost:8084/realms/egma"),
            new Claim("azp", "egma-ui"),
            new Claim("exp", expiresAt.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        ], "Bearer"));

        await _events.TokenValidated(new TokenValidatedContext(httpContext, _scheme, new JwtBearerOptions()) { Principal = principal });

        var activity = Assert.Single(_activities);
        Assert.Equal("authenticate", activity.OperationName);
        Assert.Equal(request.SpanId, activity.ParentSpanId);
        Assert.Equal("succeeded", activity.GetTagItem("auth.outcome"));
        Assert.Equal("user-42", activity.GetTagItem("enduser.id"));
        Assert.Equal("read", activity.GetTagItem("enduser.roles"));
        Assert.Equal("http://localhost:8084/realms/egma", activity.GetTagItem("auth.token.issuer"));
        Assert.Equal("egma-ui", activity.GetTagItem("auth.token.client_id"));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(expiresAt).ToString("O"), activity.GetTagItem("auth.token.expires_at"));
        Assert.Equal(ActivityStatusCode.Unset, activity.Status);
        Assert.Contains(_measurements, m => m.Instrument == "egma.authentication.results" && Equals(m.Tags["auth.outcome"], "succeeded"));
        Assert.Contains(_measurements, m => m.Instrument == "egma.authentication.duration" && Equals(m.Tags["auth.outcome"], "succeeded"));
    }

    [Fact]
    public async Task TokenValidated_NormalizesConfiguredClientRolesAndSubjectBeforeRecording()
    {
        var context = CreateHttpContext();
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", "subject-42"),
            new Claim("resource_access", """{"egma-ui":{"roles":["read","write"]},"other":{"roles":["admin"]}}""")
        ], "Bearer");
        var principal = new ClaimsPrincipal(identity);

        await _events.TokenValidated(new TokenValidatedContext(context, _scheme, new JwtBearerOptions()) { Principal = principal });

        Assert.Equal("subject-42", principal.FindFirst(AuthClaimTypes.UserId)?.Value);
        Assert.Equal(new[] { "read", "write" }, principal.FindAll(AuthClaimTypes.Role).Select(claim => claim.Value));
        var activity = Assert.Single(_activities);
        Assert.Equal("subject-42", activity.GetTagItem("enduser.id"));
        Assert.Equal("read,write", activity.GetTagItem("enduser.roles"));
    }

    [Fact]
    public async Task AuthenticationFailed_RecordsErrorSpanWithFailureAndNoDuplicateOnChallenge()
    {
        var httpContext = CreateHttpContext();
        var failure = new SecurityTokenExpiredException("The token is expired.");

        await _events.AuthenticationFailed(new AuthenticationFailedContext(httpContext, _scheme, new JwtBearerOptions()) { Exception = failure });
        await _events.Challenge(new JwtBearerChallengeContext(httpContext, _scheme, new JwtBearerOptions(), new AuthenticationProperties())
        {
            AuthenticateFailure = failure,
        });

        var activity = Assert.Single(_activities);
        Assert.Equal("failed", activity.GetTagItem("auth.outcome"));
        Assert.Equal(nameof(SecurityTokenExpiredException), activity.GetTagItem("auth.failure.type"));
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Equal("The token is expired.", activity.StatusDescription);
    }

    [Fact]
    public async Task Challenge_WithoutToken_RecordsMissingTokenSpan()
    {
        await _events.Challenge(new JwtBearerChallengeContext(CreateHttpContext(), _scheme, new JwtBearerOptions(), new AuthenticationProperties()));

        var activity = Assert.Single(_activities);
        Assert.Equal("challenge", activity.GetTagItem("auth.outcome"));
        Assert.Equal("MissingToken", activity.GetTagItem("auth.failure.type"));
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
    }

    [Fact]
    public async Task Forbidden_RecordsForbiddenSpanWithUser()
    {
        var httpContext = CreateHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthClaimTypes.UserId, "user-7")], "Bearer"));

        await _events.Forbidden(new ForbiddenContext(httpContext, _scheme, new JwtBearerOptions()));

        var activity = Assert.Single(_activities);
        Assert.Equal("forbidden", activity.GetTagItem("auth.outcome"));
        Assert.Equal("user-7", activity.GetTagItem("enduser.id"));
        Assert.Contains(_measurements, m => m.Instrument == "egma.authentication.results" && Equals(m.Tags["auth.outcome"], "forbidden"));
    }

    [Fact]
    public async Task Forbidden_UsesHttpContextUserWhenEventPrincipalIsMissing()
    {
        var httpContext = CreateHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthClaimTypes.UserId, "user-7")], "Bearer"));
        var context = new ForbiddenContext(httpContext, _scheme, new JwtBearerOptions()) { Principal = null! };

        await _events.Forbidden(context);

        Assert.Equal("user-7", Assert.Single(_activities).GetTagItem("enduser.id"));
    }

    [Fact]
    public async Task Events_LogStructuredUserAndClaimInformation()
    {
        var logger = new CapturingLogger();
        using var services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(new CapturingProvider(logger)))
            .BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthClaimTypes.UserId, "user-7")], "Bearer"));
        context.User = principal;

        await _events.TokenValidated(new TokenValidatedContext(context, _scheme, new JwtBearerOptions()) { Principal = principal });
        await _events.Forbidden(new ForbiddenContext(context, _scheme, new JwtBearerOptions()));
        await _events.TokenValidated(new TokenValidatedContext(context, _scheme, new JwtBearerOptions())
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity())
        });
        await _events.TokenValidated(new TokenValidatedContext(context, _scheme, new JwtBearerOptions()) { Principal = null });
        context.User = new ClaimsPrincipal();
        await _events.Forbidden(new ForbiddenContext(context, _scheme, new JwtBearerOptions()));

        Assert.Contains(logger.Entries, entry => entry.EventId == 4007 && Equals(entry.Properties["UserId"], "user-7"));
        Assert.Contains(logger.Entries, entry => entry.EventId == 4006 && Equals(entry.Properties["UserId"], "user-7"));
        Assert.Contains(logger.Entries, entry => entry.EventId == 4006 && entry.Properties["UserId"] is null);
        Assert.Contains(logger.Entries, entry => entry.EventId == 4008);
    }

    [Fact]
    public async Task Challenge_WithExplicitError_UsesProviderDetails()
    {
        await _events.Challenge(new JwtBearerChallengeContext(CreateHttpContext(), _scheme, new JwtBearerOptions(), new AuthenticationProperties())
        {
            Error = "invalid_token",
            ErrorDescription = "Token expired"
        });

        var activity = Assert.Single(_activities);
        Assert.Equal("invalid_token", activity.GetTagItem("auth.failure.type"));
        Assert.Equal("Token expired", activity.StatusDescription);
    }

    [Fact]
    public void RecordAuthentication_UsesRouteAndFailureTypeWhenReasonIsMissing()
    {
        var context = CreateHttpContext();
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("/items/{id}"), 0,
            EndpointMetadataCollection.Empty, "item"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "subject")], "Bearer"));
        AuthorizationTelemetry.RecordAuthentication(context, _scheme.Name, "failed", principal, failureType: "test-error");

        var activity = Assert.Single(_activities);
        Assert.Equal("/items/{id}", activity.GetTagItem("http.route"));
        Assert.Equal("test-error", activity.StatusDescription);
        Assert.Null(activity.GetTagItem("enduser.id"));
    }

    public void Dispose()
    {
        _activityListener.Dispose();
        _meterListener.Dispose();
    }

    private void Capture(Instrument instrument, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var dictionary = new Dictionary<string, object?>();
        foreach (var tag in tags)
            dictionary[tag.Key] = tag.Value;
        if (Equals(dictionary.GetValueOrDefault("auth.scheme"), _scheme.Name))
            lock (_measurements) _measurements.Add((instrument.Name, dictionary));
    }

    private static DefaultHttpContext CreateHttpContext()
    {
        var httpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() };
        httpContext.Request.Path = "/api/quotes";
        return httpContext;
    }

    private sealed class CapturingProvider(CapturingLogger logger) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => logger;
        public void Dispose() { }
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<(int EventId, Dictionary<string, object?> Properties)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = state is IEnumerable<KeyValuePair<string, object?>> values
                ? values.ToDictionary(value => value.Key, value => value.Value)
                : [];
            _ = formatter(state, exception);
            Entries.Add((eventId.Id, properties));
        }
    }
}
