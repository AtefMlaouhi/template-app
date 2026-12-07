using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Egma.Technical.Observability;

using Configurations;

/// <summary>
/// Creates dedicated tracer providers for MassTransit, RabbitMQ, and Azure Service Bus so they appear as separate
/// services in distributed tracing systems (Zipkin, Jaeger, etc.). This creates a clear visual chain:
/// <c>app → MassTransit → RabbitMQ</c> and <c>app → MassTransit → Azure Service Bus</c> instead of showing
/// all communication at the application level.
/// </summary>
internal static class MessagingTracing
{
    private const string RabbitMqServiceName = "RabbitMQ";
    private const string AzureServiceBusServiceName = "AzureServiceBus";

    internal static void AddMessagingTracing(this WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri)
    {
        var protocol = ObservabilityResource.UsesHttpProtobuf(observabilityConfiguration) ? OtlpExportProtocol.HttpProtobuf : OtlpExportProtocol.Grpc;

        AddMassTransitTracing(builder, observabilityConfiguration, collectorUri, protocol);
        AddRabbitMqTracing(builder, observabilityConfiguration, collectorUri, protocol);
        AddAzureServiceBusTracing(builder, observabilityConfiguration, collectorUri, protocol);
    }

    private static void AddMassTransitTracing(WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri, OtlpExportProtocol protocol)
    {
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
            .AddSource("Egma.Technical.Messaging.Notifications")
            .AddSource("Egma.Technical.Messaging.External")
            .AddProcessor(new MassTransitPeerServiceProcessor())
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

    private static void AddRabbitMqTracing(WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri, OtlpExportProtocol protocol)
    {
        var tracerProviderBuilder = Sdk.CreateTracerProviderBuilder()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: RabbitMqServiceName,
                    serviceInstanceId: ObservabilityResource.ServiceInstanceId,
                    autoGenerateServiceInstanceId: false)
                .AddAttributes(new Dictionary<string, object>
                {
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT] = builder.Environment.EnvironmentName,
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT_NAME] = builder.Environment.EnvironmentName,
                    [ObservabilityConstants.ENV] = builder.Environment.EnvironmentName,
                }))
            .AddRabbitMQInstrumentation()
            .AddSource("RabbitMQ.Client")
            .AddSource("RabbitMQ.Client.Publisher")
            .AddSource("RabbitMQ.Client.Subscriber")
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

    private static void AddAzureServiceBusTracing(WebApplicationBuilder builder, ObservabilityConfiguration observabilityConfiguration, Uri collectorUri, OtlpExportProtocol protocol)
    {
        var tracerProviderBuilder = Sdk.CreateTracerProviderBuilder()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: AzureServiceBusServiceName,
                    serviceInstanceId: ObservabilityResource.ServiceInstanceId,
                    autoGenerateServiceInstanceId: false)
                .AddAttributes(new Dictionary<string, object>
                {
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT] = builder.Environment.EnvironmentName,
                    [ObservabilityResource.DEPLOYMENT_ENVIRONMENT_NAME] = builder.Environment.EnvironmentName,
                    [ObservabilityConstants.ENV] = builder.Environment.EnvironmentName,
                }))
            .AddSource("Azure.Messaging.ServiceBus")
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

    private sealed class MassTransitPeerServiceProcessor : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data)
        {
            if (IsMassTransitBusOperation(data))
            {
                data.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.RABBITMQ);
            }
        }

        private static bool IsMassTransitBusOperation(Activity activity)
        {
            return activity.OperationName.Contains("publish", StringComparison.OrdinalIgnoreCase)
                || activity.OperationName.Contains("send", StringComparison.OrdinalIgnoreCase)
                || activity.Tags.Any(t => t.Key == "messaging.operation");
        }
    }

    private sealed class RabbitMqPeerServiceProcessor : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data) => data.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.RABBITMQ);
    }

    /// <summary>Flushes and disposes the provider on shutdown.</summary>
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
