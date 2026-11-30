using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Egma.Template.Api.Extensions.Observability;

using Configurations;

/// <summary>
/// MassTransit is the component that talks to RabbitMQ, not the application itself. The RabbitMQ client spans are
/// therefore exported by a dedicated tracer provider whose <c>service.name</c> is MassTransit, so that Zipkin (and any
/// OTLP backend) draws <c>egma.trading.api → Masstransit → RabbitMq</c> instead of <c>egma.trading.api → RabbitMq</c>.
/// Spans keep the same trace, so the full chain stays visible in a single trace.
/// </summary>
[ExcludeFromCodeCoverage]
internal static class MessagingTracing
{
    internal static void AddMessagingTracing(this WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri)
    {
        var protocol = ObservabilityResource.UsesHttpProtobuf(observabilityConfiguration) ? OtlpExportProtocol.HttpProtobuf : OtlpExportProtocol.Grpc;
        var tracerProviderBuilder = Sdk.CreateTracerProviderBuilder()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: ObservabilityConstants.MASS_TRANSIT,
                    serviceInstanceId: ObservabilityResource.ServiceInstanceId,
                    autoGenerateServiceInstanceId: false)
                .AddAttributes(new Dictionary<string, object>
                {
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT] = builder.Environment.EnvironmentName,
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT_NAME] = builder.Environment.EnvironmentName,
                    [ObservabilityConstants.ENV] = builder.Environment.EnvironmentName,
                    [ObservabilityConstants.APP_NAME] = ObservabilityResource.GetServiceName(builder.Environment),
                }))
            .AddRabbitMQInstrumentation()
            .AddProcessor(new RabbitMqPeerServiceProcessor())
            .AddOtlpExporter(otlpOptions =>
            {
                otlpOptions.Endpoint = ObservabilityResource.GetSignalEndpoint(collectorUri, observabilityConfiguration, "traces");
                otlpOptions.Protocol = protocol;
            });

        if (observabilityConfiguration.UseZipkin)
        {
#pragma warning disable CS0618
            tracerProviderBuilder.AddZipkinExporter(zipkinOptions => builder.Configuration.GetSection("Zipkin").Bind(zipkinOptions));
#pragma warning restore CS0618
        }

        builder.Services.AddHostedService(_ => new TracerProviderLifetime(tracerProviderBuilder.Build()));
    }

    private sealed class RabbitMqPeerServiceProcessor : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data) => data.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.RABBITMQ);
    }

    /// <summary>Flushes and disposes the provider on shutdown (registered before MassTransit, so it stops after the bus).</summary>
    private sealed class TracerProviderLifetime(TracerProvider? tracerProvider) : IHostedService, IDisposable
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            tracerProvider?.ForceFlush();
            return Task.CompletedTask;
        }

        public void Dispose() => tracerProvider?.Dispose();
    }
}
