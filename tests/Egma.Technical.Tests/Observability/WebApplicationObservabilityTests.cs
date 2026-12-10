using System.Net;
using System.Diagnostics;
using Egma.Technical.Observability;
using Egma.Technical.ExternalServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Instrumentation.Http;
using OpenTelemetry.Instrumentation.SqlClient;
using OpenTelemetry.Instrumentation.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

namespace Egma.Technical.Tests.Observability;

public class WebApplicationObservabilityTests
{
    [Fact]
    public async Task EnabledTelemetry_ExportsExternalServiceTracesAndMetrics()
    {
        var builder = CreateBuilder(true, true, "http://127.0.0.1:1");
        builder.AddTelemetry();
        var traces = new ExternalServiceTestExporter<Activity>();
        var metrics = new ExternalServiceTestExporter<Metric>();
        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing => tracing.AddProcessor(new SimpleActivityExportProcessor(traces)))
            .WithMetrics(metricBuilder => metricBuilder.AddReader(new BaseExportingMetricReader(metrics)));
        await using var app = builder.Build();
        _ = app.Services.GetRequiredService<TracerProvider>();
        var meterProvider = app.Services.GetRequiredService<MeterProvider>();

        using (ExternalServiceTelemetry.Source.StartActivity("external-service-registration-test"))
            ExternalServiceTelemetry.Record("registration-test", "GET", "success", 200, 1);
        meterProvider.ForceFlush();

        Assert.Contains(traces.Items, activity =>
            activity.Source.Name == ExternalServiceTelemetry.SourceName && activity.OperationName == "external-service-registration-test");
        Assert.Contains(metrics.Items, metric => metric.Name == "egma.external_services.requests");
        Assert.Contains(metrics.Items, metric => metric.Name == "egma.external_services.duration");
    }

    [Fact]
    public async Task DisabledTelemetry_DoesNotRequireCollectorOrExposeMetrics()
    {
        var builder = CreateBuilder(false, false, "invalid");
        builder.AddTelemetry();
        await using var app = builder.Build();
        app.UseTelemetry();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var response = await client.GetAsync("/q/metrics");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EnabledTelemetry_RejectsInvalidCollector(bool traces, bool metrics)
    {
        var builder = CreateBuilder(traces, metrics, "invalid");
        var error = Assert.Throws<InvalidOperationException>(() => builder.AddTelemetry());
        Assert.Contains("CollectorUri", error.Message);
    }

    [Fact]
    public void MissingTelemetrySection_RequiresCollectorForDefaultEnabledExporters()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddTelemetry());
        Assert.Contains("CollectorUri", exception.Message);
    }

    [Theory]
    [InlineData(true, false, "grpc")]
    [InlineData(false, true, "http/protobuf")]
    [InlineData(true, true, "http/protobuf")]
    public async Task EnabledTelemetry_StartsAndMapsMetricsOnlyWhenConfigured(bool traces, bool metrics, string protocol)
    {
        var builder = CreateBuilder(traces, metrics, "http://127.0.0.1:1", protocol);
        builder.AddTelemetry();
        await using var app = builder.Build();
        app.UseTelemetry();
        app.MapGet("/hello", () => Results.Ok("ok"));
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var hello = await client.GetAsync("/hello");
        using var response = await client.GetAsync("/q/metrics");
        Assert.Equal(HttpStatusCode.OK, hello.StatusCode);
        Assert.Equal(metrics ? HttpStatusCode.OK : HttpStatusCode.NotFound, response.StatusCode);
        if (metrics)
            Assert.Contains("http", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        await app.StopAsync();
    }

    [Fact]
    public async Task TracingInstrumentation_ConfiguresFiltersAndServiceEnrichment()
    {
        var builder = CreateBuilder(true, false, "http://collector.invalid", "http/protobuf");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:KeycloakUri"] = "http://idp.invalid",
            ["OpenTelemetry:LokiUri"] = "http://loki.invalid",
            ["OpenTelemetry:ElasticSearchUri"] = "http://elastic.invalid"
        });
        builder.AddTelemetry();
        await using var app = builder.Build();
        await app.StartAsync();

        var asp = app.Services.GetRequiredService<IOptionsMonitor<AspNetCoreTraceInstrumentationOptions>>().CurrentValue;
        var http = app.Services.GetRequiredService<IOptionsMonitor<HttpClientTraceInstrumentationOptions>>().CurrentValue;
        var sql = app.Services.GetRequiredService<IOptionsMonitor<SqlClientTraceInstrumentationOptions>>().CurrentValue;
        var ef = app.Services.GetRequiredService<IOptionsMonitor<EntityFrameworkInstrumentationOptions>>().CurrentValue;
        Assert.NotNull(asp.Filter);
        var context = new DefaultHttpContext();
        foreach (var path in new[] { "/q/health", "/q/health/ready", "/q/healthy", "/q/metrics", "/swagger/v1/swagger.json" })
        {
            context.Request.Path = path;
            Assert.False(asp.Filter(context));
        }
        context.Request.Path = "/api/items";
        Assert.True(asp.Filter(context));
        Assert.True(sql.SetDbStatementForText);
        Assert.True(ef.SetDbStatementForText);

        foreach (var (uri, service) in new[]
        {
            ("http://idp.invalid/authorize", "KEYCLOAK"),
            ("http://loki.invalid/logs", "LOKI"),
            ("http://elastic.invalid/logs", "ELASTICSEARCH"),
            ("http://collector.invalid/v1/traces", "ZIPKIN")
        })
        {
            using var activity = new Activity("test-http").Start();
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            Assert.NotNull(http.EnrichWithHttpRequestMessage);
            http.EnrichWithHttpRequestMessage(activity, request);
            Assert.Equal(service, activity.GetTagItem("peer.service"));
            Assert.Equal(request.RequestUri!.Host, activity.GetTagItem("net.peer.name"));
            Assert.Equal(service == "KEYCLOAK" ? "GET KEYCLOAK /authorize" : $"Export to {service}", activity.DisplayName);
        }

        using var unrelatedActivity = new Activity("unrelated").Start();
        using var unrelatedRequest = new HttpRequestMessage(HttpMethod.Get, "http://other.invalid/path");
        Assert.NotNull(http.EnrichWithHttpRequestMessage);
        http.EnrichWithHttpRequestMessage(unrelatedActivity, unrelatedRequest);
        Assert.Null(unrelatedActivity.GetTagItem("peer.service"));
        using var requestWithoutUri = new HttpRequestMessage();
        http.EnrichWithHttpRequestMessage(unrelatedActivity, requestWithoutUri);
        Assert.Null(unrelatedActivity.GetTagItem("peer.service"));
        using var collectorRequest = new HttpRequestMessage(HttpMethod.Post, "http://collector.invalid/v1/traces");
        using var collectorResponse = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { RequestMessage = collectorRequest };
        Assert.NotNull(http.EnrichWithHttpResponseMessage);
        http.EnrichWithHttpResponseMessage(unrelatedActivity, collectorResponse);
        Assert.Equal(false, unrelatedActivity.GetTagItem("otel.export.success"));
        Assert.Equal(503, unrelatedActivity.GetTagItem("http.status_code"));
        using var unrelatedResponse = new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = unrelatedRequest };
        using var noRequestResponse = new HttpResponseMessage(HttpStatusCode.OK);
        using var requestWithoutAddress = new HttpRequestMessage();
        using var responseWithoutAddress = new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = requestWithoutAddress };
        using var noExportActivity = new Activity("not-export").Start();
        http.EnrichWithHttpResponseMessage(noExportActivity, unrelatedResponse);
        http.EnrichWithHttpResponseMessage(noExportActivity, noRequestResponse);
        http.EnrichWithHttpResponseMessage(noExportActivity, responseWithoutAddress);
        Assert.Null(noExportActivity.GetTagItem("otel.export.success"));

        using var sqlActivity = new Activity("test-sql").Start();
        Assert.NotNull(sql.Enrich);
        sql.Enrich(sqlActivity, "event", new object());
        Assert.Equal("sql-server", sqlActivity.GetTagItem("peer.service"));

        using var efActivity = new Activity("test-ef").Start();
        using var connection = new SqlConnection("Server=localhost;Database=sample");
        using var command = connection.CreateCommand();
        Assert.NotNull(ef.EnrichWithIDbCommand);
        ef.EnrichWithIDbCommand(efActivity, command);
        Assert.Equal("sample", efActivity.GetTagItem("db.database"));
    }

    [Fact]
    public async Task ProductionTracing_DoesNotCaptureSqlText_AndUsesAuthorityAsIdentityProvider()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:ExportTraces"] = "true",
            ["OpenTelemetry:ExportMetrics"] = "false",
            ["OpenTelemetry:CollectorUri"] = "http://127.0.0.1:1",
            ["OpenTelemetry:UseZipkin"] = "true",
            ["Zipkin:Endpoint"] = "http://127.0.0.1:1/api/v2/spans",
            ["Auth:Authority"] = "http://idp.invalid/realms/test"
        });
        builder.AddTelemetry();
        await using var app = builder.Build();
        await app.StartAsync();
        var sql = app.Services.GetRequiredService<IOptionsMonitor<SqlClientTraceInstrumentationOptions>>().CurrentValue;
        var ef = app.Services.GetRequiredService<IOptionsMonitor<EntityFrameworkInstrumentationOptions>>().CurrentValue;
        var http = app.Services.GetRequiredService<IOptionsMonitor<HttpClientTraceInstrumentationOptions>>().CurrentValue;
        Assert.False(sql.SetDbStatementForText);
        Assert.False(ef.SetDbStatementForText);
        using var activity = new Activity("test-http").Start();
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://idp.invalid/authorize");
        Assert.NotNull(http.EnrichWithHttpRequestMessage);
        http.EnrichWithHttpRequestMessage(activity, request);
        Assert.Equal("KEYCLOAK", activity.GetTagItem("peer.service"));
    }

    [Fact]
    public async Task Tracing_SetsPeerServiceForMassTransitSpans()
    {
        var builder = CreateBuilder(true, false, "http://127.0.0.1:1");
        builder.AddTelemetry();
        await using var app = builder.Build();
        await app.StartAsync();
        using var source = new ActivitySource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName);
        using var activity = source.StartActivity("mass-transit-test", ActivityKind.Producer);
        Assert.NotNull(activity);
        activity.Stop();
        Assert.Equal("Masstransit", activity.GetTagItem("peer.service"));
        await app.StopAsync();
    }

    private static WebApplicationBuilder CreateBuilder(bool traces, bool metrics, string collector, string protocol = "grpc")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:ExportTraces"] = traces.ToString(),
            ["OpenTelemetry:ExportMetrics"] = metrics.ToString(),
            ["OpenTelemetry:CollectorUri"] = collector,
            ["OpenTelemetry:Protocol"] = protocol
        });
        return builder;
    }
}
