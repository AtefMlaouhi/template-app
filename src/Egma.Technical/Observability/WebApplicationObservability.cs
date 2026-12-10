using OpenTelemetry;
using OpenTelemetry.Trace;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Instrumentation.EntityFrameworkCore;
using System.Diagnostics;
using Egma.Technical.Authorizations;
using Egma.Technical.Configurations;
using Egma.Technical.Extensions;
using Egma.Technical.ExternalServices;
using Egma.Technical.Observability.Configurations;

namespace Egma.Technical.Observability;

public static class WebApplicationObservability
{
    public static void AddTelemetry(this WebApplicationBuilder builder)
    {

        var observabilityConfig = builder.Configuration.GetSection(ObservabilityConfiguration.SectionName).Get<ObservabilityConfiguration>() ?? new ObservabilityConfiguration();

        if (!observabilityConfig.ExportMetrics && !observabilityConfig.ExportTraces)
        {
            return;
        }

        MassTransitRabbitMqObservability.AddMassTransitRabbitMqObservability();
        MassTransitAzureServiceBusObservability.AddMassTransitAzureServiceBusObservability();

        var collectorUri = GetValidatedCollectorUri(observabilityConfig);
        var otel = builder.Services.AddOpenTelemetry();

        otel.UseOtlpExporterTelemetry(builder, observabilityConfig, collectorUri)
            .AddTracingTelemetry(builder, observabilityConfig)
            .AddMetricsTelemetry(builder, observabilityConfig);

        if (observabilityConfig.ExportTraces)
        {
            builder.AddMessagingTracing(observabilityConfig, collectorUri);
            builder.AddHangfireTracingProvider(observabilityConfig, collectorUri);
        }
    }

    public static void UseTelemetry(this WebApplication app)
    {
        var observabilityConfig = app.Configuration.GetSection(ObservabilityConfiguration.SectionName).Get<ObservabilityConfiguration>() ?? new ObservabilityConfiguration();
        if (!observabilityConfig.ExportMetrics)
        {
            return;
        }

        app.MapPrometheusScrapingEndpoint(ObservabilityConstants.METRICS_PATH).AllowAnonymous();
    }

    private static Uri GetValidatedCollectorUri(ObservabilityConfiguration observabilityConfiguration)
    {
        if (Uri.TryCreate(observabilityConfiguration.CollectorUri, UriKind.Absolute, out var collectorUri))
        {
            return collectorUri;
        }

        throw new InvalidOperationException(
            $"'{ObservabilityConfiguration.SectionName}:{nameof(ObservabilityConfiguration.CollectorUri)}' must be a valid absolute URI when " +
            $"'{nameof(ObservabilityConfiguration.ExportTraces)}' or '{nameof(ObservabilityConfiguration.ExportMetrics)}' is enabled " +
            $"(current value: '{observabilityConfiguration.CollectorUri}'). " +
            $"Set it in appsettings or via the 'OpenTelemetry__CollectorUri' environment variable.");
    }

    private static IOpenTelemetryBuilder UseOtlpExporterTelemetry(this IOpenTelemetryBuilder builder, WebApplicationBuilder webAppBuilder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri)
    {
        builder.ConfigureResource(resource =>
        {
            resource.AddService(
                serviceName: ObservabilityResource.GetServiceName(webAppBuilder.Environment),
                serviceInstanceId: ObservabilityResource.ServiceInstanceId,
                autoGenerateServiceInstanceId: false);
            var globalOpenTelemetryAttributes = new List<KeyValuePair<string, object>>
            {
                new(ObservabilityResource.DEPLOYMENT_ENVIRONMENT, webAppBuilder.Environment.EnvironmentName),
                new(ObservabilityResource.DEPLOYMENT_ENVIRONMENT_NAME, webAppBuilder.Environment.EnvironmentName),
                new(ObservabilityConstants.ENV, webAppBuilder.Environment.EnvironmentName),
                new(ObservabilityConstants.APP_ID, webAppBuilder.Environment.ApplicationName),
                new(ObservabilityConstants.APP_NAME, ObservabilityResource.GetServiceName(webAppBuilder.Environment)),
                new(ObservabilityConstants.DB_SYSTEM, ObservabilityConstants.SQL_SERVER),
                new(ObservabilityConstants.DB_SERVER, ObservabilityConstants.SQL_SERVER),
                new(ObservabilityConstants.DB_NAME, "Egma Template Database")
            };
            resource.AddAttributes(globalOpenTelemetryAttributes);
        });

        var protocol = ObservabilityResource.UsesHttpProtobuf(observabilityConfiguration) ? OtlpExportProtocol.HttpProtobuf : OtlpExportProtocol.Grpc;

        if (observabilityConfiguration.ExportMetrics)
        {
            builder.WithMetrics(metrics => metrics
                .AddOtlpExporter(otlpOptions =>
                {
                    otlpOptions.Endpoint = ObservabilityResource.GetSignalEndpoint(collectorUri, observabilityConfiguration, "metrics");
                    otlpOptions.Protocol = protocol;
                }));
        }

        if (observabilityConfiguration.ExportTraces)
        {
            builder.WithTracing(tracing =>
            {
                tracing.AddProcessor(new MessagingServiceNameProcessor());
                tracing.AddOtlpExporter(otlpOptions =>
                {
                    otlpOptions.Endpoint = ObservabilityResource.GetSignalEndpoint(collectorUri, observabilityConfiguration, "traces");
                    otlpOptions.Protocol = protocol;
                });
            });
        }

        return builder;
    }

    private static IOpenTelemetryBuilder AddTracingTelemetry(this IOpenTelemetryBuilder openTelemetry, WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration)
    {
        if (!observabilityConfiguration.ExportTraces)
        {
            return openTelemetry;
        }

        return openTelemetry.AddTracing(builder, observabilityConfiguration);
    }

    private static IOpenTelemetryBuilder AddMetricsTelemetry(this IOpenTelemetryBuilder openTelemetry, WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration)
    {
        if (!observabilityConfiguration.ExportMetrics)
        {
            return openTelemetry;
        }

        return openTelemetry.AddMetrics(builder, observabilityConfiguration);
    }

    private static IOpenTelemetryBuilder AddTracing(this IOpenTelemetryBuilder openTelemetry, WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration) =>
        openTelemetry.WithTracing(traceBuilder =>
        {
            var captureDbStatementText = builder.Environment.IsDevelopment() || builder.Environment.IsLocalhostDevelopment();
            var identityProviderUri = GetIdentityProviderUri(builder.Configuration, observabilityConfiguration);
            traceBuilder.AddAspNetCoreInstrumentation(aspNetOptions =>
            {
                aspNetOptions.Filter = (url) =>
                {
                    var shouldBeFiltered = url.Request.Path.Equals(ObservabilityConstants.HEALTH_PATH)
                        || url.Request.Path.Equals(ObservabilityConstants.HEALTH_READY_PATH)
                        || url.Request.Path.Equals(ObservabilityConstants.HEALTH_DETAILS_PATH)
                        || url.Request.Path.Equals(ObservabilityConstants.METRICS_PATH)
                        || url.Request.Path.StartsWithSegments(ObservabilityConstants.SWAGGER_PATH);

                    return !shouldBeFiltered;
                };

                aspNetOptions.RecordException = true;
            });
            traceBuilder.AddHttpClientInstrumentation(httpOptions =>
            {
                httpOptions.RecordException = true;

                httpOptions.EnrichWithHttpRequestMessage = (activity, request) =>
                    EnrichRequestWithServiceTags(activity, request, observabilityConfiguration, identityProviderUri);

                httpOptions.EnrichWithHttpResponseMessage = (activity, response) =>
                {
                    var requestUri = response.RequestMessage?.RequestUri?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(observabilityConfiguration.CollectorUri) &&
                        requestUri.StartsWith(observabilityConfiguration.CollectorUri, StringComparison.OrdinalIgnoreCase))
                    {
                        activity.SetTag(ObservabilityConstants.OTEL_EXPORT_SUCCESS, response.IsSuccessStatusCode);
                        activity.SetTag(ObservabilityConstants.HTTP_STATUS_CODE, (int)response.StatusCode);
                    }
                };
            });
            traceBuilder.AddSource(observabilityConfiguration.TracingExporter ?? builder.Environment.ApplicationName);
            traceBuilder.AddSource(AuthorizationTelemetry.SourceName);
            traceBuilder.AddSource(IdentityProviderTelemetry.SourceName);
            traceBuilder.AddSource(ExternalServiceTelemetry.SourceName);

            traceBuilder.AddSqlClientInstrumentation(option =>
            {
                option.SetDbStatementForText = captureDbStatementText;
                option.RecordException = true;
                option.Enrich = (activity, eventName, rawObject) =>
                {
                    activity.SetTag(ObservabilityConstants.DB_SYSTEM, ObservabilityConstants.SQL_SERVER);
                    activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.SQL_SERVER);
                };
            });
            traceBuilder.AddEntityFrameworkCoreInstrumentation(entityFrameworkInstrumentation =>
            {
                entityFrameworkInstrumentation.SetDbStatementForText = captureDbStatementText;
                entityFrameworkInstrumentation.SetDbStatementForStoredProcedure = true;
                entityFrameworkInstrumentation.EnrichWithIDbCommand = (activity, command) =>
                {
                    activity.SetTag(ObservabilityConstants.DB_COMMAND_TYPE, command.CommandType.ToString());
                    activity.SetTag(ObservabilityConstants.DB_SYSTEM, ObservabilityConstants.SQL_SERVER);
                    activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.SQL_SERVER);

                    if (command.Connection is Microsoft.Data.SqlClient.SqlConnection sqlConn)
                    {
                        activity.SetTag(ObservabilityConstants.DB_DATABASE, sqlConn.Database);
                        activity.SetTag(ObservabilityConstants.DB_DATA_SOURCE, sqlConn.DataSource);
                    }
                };
            });
            traceBuilder.AddRedisInstrumentation();
            traceBuilder.AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName);
            // RabbitMQ client spans are exported under the MassTransit service (see MessagingTracing).
            // Hangfire job spans are exported via dedicated tracer provider (see HangfireTracing).

            if (observabilityConfiguration.UseZipkin)
            {
#pragma warning disable CS0618
                traceBuilder.AddZipkinExporter()
                    .ConfigureServices(services =>
                    {
                        services.Configure<ZipkinExporterOptions>(builder.Configuration.GetSection("Zipkin"));
                        services.Configure<EntityFrameworkInstrumentationOptions>(builder.Configuration.GetSection("Zipkin:SQLTracingSettings"));
                    });
#pragma warning restore CS0618
            }
        });

    private static string? GetIdentityProviderUri(IConfiguration configuration, ObservabilityConfiguration observabilityConfiguration)
    {
        if (!string.IsNullOrWhiteSpace(observabilityConfiguration.KeycloakUri))
            return observabilityConfiguration.KeycloakUri;

        var authority = configuration[$"{AuthOptions.SectionName}:{nameof(AuthOptions.Authority)}"];
        return Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri)
            ? authorityUri.GetLeftPart(UriPartial.Authority)
            : null;
    }

    private static void EnrichRequestWithServiceTags(System.Diagnostics.Activity activity, HttpRequestMessage request, ObservabilityConfiguration observabilityConfiguration, string? identityProviderUri)
    {
        if (request.RequestUri is null) return;

        (string? Prefix, string Service)[] serviceMap =
        [
            (identityProviderUri, ObservabilityConstants.KEYCLOAK),
            (observabilityConfiguration.LokiUri, ObservabilityConstants.LOKI),
            (observabilityConfiguration.ElasticSearchUri, ObservabilityConstants.ELASTICSEARCH),
            (observabilityConfiguration.CollectorUri, ObservabilityConstants.ZIPKIN),
        ];

        var uri = request.RequestUri.ToString();
        var match = Array.Find(serviceMap, x => !string.IsNullOrEmpty(x.Prefix) && uri.StartsWith(x.Prefix, StringComparison.OrdinalIgnoreCase));
        if (match == default) return;

        activity.SetTag(ObservabilityConstants.PEER_SERVICE, match.Service);
        activity.SetTag(ObservabilityConstants.NET_PEER_NAME, request.RequestUri.Host);
        activity.SetTag(ObservabilityConstants.NET_PEER_PORT, request.RequestUri.Port.ToString());
        activity.SetTag(ObservabilityConstants.HTTP_TARGET_SERVICE, match.Service);
        activity.SetTag(ObservabilityConstants.RPC_SERVICE, match.Service);
        activity.DisplayName = match.Service == ObservabilityConstants.KEYCLOAK
            ? $"{request.Method.Method} {match.Service} {request.RequestUri.AbsolutePath}"
            : $"Export to {match.Service}";
    }

    private static IOpenTelemetryBuilder AddMetrics(this IOpenTelemetryBuilder openTelemetry, WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration) =>
        openTelemetry.WithMetrics(metricBuilder =>
        {
            metricBuilder.AddMeter(observabilityConfiguration.MetricsExporter ?? builder.Environment.ApplicationName);
            metricBuilder.AddAspNetCoreInstrumentation();
            metricBuilder.AddHttpClientInstrumentation();
            metricBuilder.AddProcessInstrumentation();
            metricBuilder.AddRuntimeInstrumentation();
            metricBuilder.AddSqlClientInstrumentation();
            metricBuilder.AddMeter("Microsoft.AspNetCore.Hosting");
            metricBuilder.AddMeter("Microsoft.AspNetCore.Server.Kestrel");
            metricBuilder.AddMeter("Microsoft.AspNetCore.Authentication");
            metricBuilder.AddMeter("Microsoft.AspNetCore.Authorization");
            metricBuilder.AddMeter(AuthorizationTelemetry.SourceName);
            metricBuilder.AddMeter(IdentityProviderTelemetry.SourceName);
            metricBuilder.AddMeter(ExternalServiceTelemetry.SourceName);
            metricBuilder.AddMeter(IdentityProviderTelemetry.IdentityModelMeterName);
            metricBuilder.AddPrometheusExporter();
        });

    /// <summary>
    /// The application talks to MassTransit, which talks to RabbitMQ: MassTransit spans target the MassTransit service,
    /// whose own spans (exported by <see cref="MessagingTracing"/>) target RabbitMQ.
    /// </summary>
    private sealed class MessagingServiceNameProcessor : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity activity)
        {
            if (activity.Source.Name == MassTransit.Logging.DiagnosticHeaders.DefaultListenerName)
            {
                activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.MASS_TRANSIT);
            }
        }
    }
}
