using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using Egma.Template.Infrastructure.Authorizations;
using Xunit;

namespace Egma.Template.Infrastructure.Tests.Authorizations;

public sealed class IdentityProviderTelemetryTests : IDisposable
{
    private const string Authority = "http://localhost:8084/realms/egma";
    private readonly List<Activity> _activities = [];
    private readonly List<(long Value, Dictionary<string, object?> Tags)> _requests = [];
    private readonly ActivityListener _activityListener;
    private readonly MeterListener _meterListener = new();

    public IdentityProviderTelemetryTests()
    {
        _activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == IdentityProviderTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _activities.Add,
        };
        ActivitySource.AddActivityListener(_activityListener);

        _meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == IdentityProviderTelemetry.SourceName && instrument.Name == "egma.idp.requests")
                listener.EnableMeasurementEvents(instrument);
        };
        _meterListener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var dictionary = new Dictionary<string, object?>();
            foreach (var tag in tags)
                dictionary[tag.Key] = tag.Value;
            _requests.Add((value, dictionary));
        });
        _meterListener.Start();
    }

    [Theory]
    [InlineData($"{Authority}/.well-known/openid-configuration", "discovery")]
    [InlineData($"{Authority}/protocol/openid-connect/certs", "jwks")]
    [InlineData($"{Authority}/protocol/openid-connect/token", "token")]
    [InlineData($"{Authority}/protocol/openid-connect/ext/par/request", "pushed-authorization")]
    [InlineData($"{Authority}/protocol/openid-connect/token/introspect", "introspection")]
    [InlineData($"{Authority}/protocol/openid-connect/userinfo", "userinfo")]
    [InlineData($"{Authority}/protocol/openid-connect/logout", "logout")]
    [InlineData($"{Authority}/account", "other")]
    public void ResolveOperation_ClassifiesIdentityProviderEndpoints(string uri, string expected)
        => Assert.Equal(expected, IdentityProviderTelemetry.ResolveOperation(new Uri(uri)));

    [Fact]
    public async Task Handler_TracesAndMeasuresSuccessfulCall()
    {
        using var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK));

        await client.GetAsync($"{Authority}/protocol/openid-connect/certs");

        var activity = Assert.Single(_activities, a => a.OperationName == "idp jwks");
        Assert.Equal(IdentityProviderTelemetry.PeerService, activity.GetTagItem("peer.service"));
        Assert.Equal(Authority, activity.GetTagItem("idp.authority"));
        Assert.Equal(200, activity.GetTagItem("http.response.status_code"));
        Assert.Equal(ActivityStatusCode.Unset, activity.Status);
        var request = Assert.Single(_requests, r => Equals(r.Tags["idp.operation"], "jwks"));
        Assert.Equal("succeeded", request.Tags["idp.outcome"]);
    }

    [Fact]
    public async Task Handler_MarksErrorStatusWhenIdentityProviderFails()
    {
        using var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        await client.GetAsync($"{Authority}/.well-known/openid-configuration");

        var activity = Assert.Single(_activities, a => a.OperationName == "idp discovery");
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Equal("503", activity.GetTagItem("error.type"));
        var request = Assert.Single(_requests, r => Equals(r.Tags["idp.operation"], "discovery"));
        Assert.Equal("failed", request.Tags["idp.outcome"]);
    }

    [Fact]
    public async Task Handler_RecordsExceptionWhenIdentityProviderIsUnreachable()
    {
        using var client = CreateClient(_ => throw new HttpRequestException("Connection refused"));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.PostAsync($"{Authority}/protocol/openid-connect/token", null));

        var activity = Assert.Single(_activities, a => a.OperationName == "idp token");
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Equal(nameof(HttpRequestException), activity.GetTagItem("error.type"));
        Assert.Contains(activity.Events, e => e.Name == "exception");
    }

    public void Dispose()
    {
        _activityListener.Dispose();
        _meterListener.Dispose();
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond)
        => new(new IdentityProviderTelemetryHandler(Authority) { InnerHandler = new StubHandler(respond) });

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
