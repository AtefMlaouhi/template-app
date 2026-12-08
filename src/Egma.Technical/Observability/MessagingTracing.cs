using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Egma.Technical.Observability;

using Configurations;

/// <summary>
/// Creates a UNIFIED tracer provider that captures both MassTransit and RabbitMQ activities
/// in the SAME trace, ensuring the proper gateway topology in Zipkin:
///   Egma.Template.Api → MassTransit → RabbitMQ
/// 
/// RabbitMQ spans are enriched with peer.service=rabbitmq tag so Zipkin recognizes them
/// as a dependent service, even though they share the same service.name as MassTransit.
/// </summary>
internal static class MessagingTracing
{
    internal static void AddMessagingTracing(this WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri)
    {
        var protocol = ObservabilityResource.UsesHttpProtobuf(observabilityConfiguration) ? OtlpExportProtocol.HttpProtobuf : OtlpExportProtocol.Grpc;

        // UNIFIED TracerProvider: captures BOTH MassTransit and RabbitMQ activities in SAME trace
        var provider = Sdk.CreateTracerProviderBuilder()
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
            // Add both sources to SAME provider
            .AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName)
            .AddSource("RabbitMQ.Client")
            .AddRabbitMQInstrumentation()
            // Add processor to tag RabbitMQ spans as peer.service
            .AddProcessor(new RabbitMQPeerServiceBatchProcessor())
            .AddOtlpExporter(otlpOptions =>
            {
                otlpOptions.Endpoint = ObservabilityResource.GetSignalEndpoint(collectorUri, observabilityConfiguration, "traces");
                otlpOptions.Protocol = protocol;
            });

        if (observabilityConfiguration.UseZipkin)
        {
#pragma warning disable CS0618
            provider.AddZipkinExporter(zipkinOptions => builder.Configuration.GetSection("Zipkin").Bind(zipkinOptions));
#pragma warning restore CS0618
        }

        builder.Services.AddHostedService(_ => new TracerProviderLifetime(provider.Build()));
    }

    /// <summary>
    /// Batch processor that modifies RabbitMQ/MassTransit spans before export,
    /// replacing peer.service tag to show RabbitMQ as the actual service being called.
    /// </summary>
    private sealed class RabbitMQPeerServiceBatchProcessor : BaseProcessor<Activity>
    {
        // Override OnEnd to intercept before export
        public override void OnEnd(Activity activity)
        {
            // Check if this is a span that communicates with RabbitMQ
            var messagingSystem = activity.TagObjects.FirstOrDefault(kvp => kvp.Key == "messaging.system").Value?.ToString();
            var isRabbitMqSpan = (activity.Source?.Name?.StartsWith("RabbitMQ.Client") ?? false) || 
                                 messagingSystem == "rabbitmq" ||
                                 messagingSystem == "RabbitMq";
            
            if (isRabbitMqSpan)
            {
                // Replace peer.service with rabbitmq
                // This tag gets exported if we can intercept it in time
                activity.SetTag("peer.service", "rabbitmq");
            }
        }
    }

    /// <summary>Manages lifecycle of the unified tracer provider on shutdown.</summary>
    private sealed class TracerProviderLifetime(TracerProvider? provider) : IHostedService, IDisposable
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            provider?.ForceFlush();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            provider?.Dispose();
        }
    }
}
