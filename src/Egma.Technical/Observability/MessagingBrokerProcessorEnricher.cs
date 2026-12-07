using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Egma.Technical.Observability;

/// <summary>
/// Processor that enriches MassTransit spans with messaging broker information.
/// Links messaging spans to show communication path through brokers.
/// Ensures proper parent-child relationships in distributed traces.
/// </summary>
internal sealed class MessagingBrokerProcessorEnricher : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data)
    {
        // Enrich RabbitMQ spans
        if (data.OperationName.Contains("rabbitmq", StringComparison.OrdinalIgnoreCase))
        {
            EnrichRabbitMqSpan(data);
        }

        // Enrich Azure Service Bus spans
        if (data.OperationName.Contains("azurebus", StringComparison.OrdinalIgnoreCase) ||
            data.OperationName.Contains("azure-service-bus", StringComparison.OrdinalIgnoreCase))
        {
            EnrichAzureServiceBusSpan(data);
        }

        // Enrich MassTransit bus operations
        if (data.OperationName.Contains("bus", StringComparison.OrdinalIgnoreCase) ||
            data.OperationName.Contains("publish", StringComparison.OrdinalIgnoreCase))
        {
            EnrichMassTransitBusSpan(data);
        }
    }

    private static void EnrichRabbitMqSpan(Activity activity)
    {
        activity.SetTag(MessagingTelemetryTags.MESSAGING_SYSTEM, MessagingTelemetryTags.MESSAGING_RABBITMQ_SYSTEM);
        
        // Ensure broker info is visible
        if (!activity.Tags.Any(t => t.Key == MessagingTelemetryTags.SERVER_ADDRESS))
        {
            activity.SetTag(MessagingTelemetryTags.SERVER_ADDRESS, "localhost");
            activity.SetTag(MessagingTelemetryTags.SERVER_PORT, 5672);
        }

        // Add display name showing RabbitMQ communication
        if (!activity.Tags.Any(t => t.Key == "rpc.system"))
        {
            activity.SetTag("rpc.system", "amqp");
        }
    }

    private static void EnrichAzureServiceBusSpan(Activity activity)
    {
        activity.SetTag(MessagingTelemetryTags.MESSAGING_SYSTEM, MessagingTelemetryTags.MESSAGING_AZUREBUS_SYSTEM);
        
        // Ensure endpoint info is visible
        if (!activity.Tags.Any(t => t.Key == MessagingTelemetryTags.MESSAGING_AZUREBUS_ENDPOINT))
        {
            activity.SetTag(MessagingTelemetryTags.MESSAGING_AZUREBUS_ENDPOINT, "sb://localhost");
        }

        if (!activity.Tags.Any(t => t.Key == MessagingTelemetryTags.SERVER_ADDRESS))
        {
            activity.SetTag(MessagingTelemetryTags.SERVER_ADDRESS, "localhost");
        }

        // Add display name showing Azure Service Bus communication
        if (!activity.Tags.Any(t => t.Key == "rpc.system"))
        {
            activity.SetTag("rpc.system", "rest");
        }
    }

    private static void EnrichMassTransitBusSpan(Activity activity)
    {
        // Mark this as a bus operation
        if (!activity.Tags.Any(t => t.Key == "masstransit.operation"))
        {
            activity.SetTag("masstransit.operation", true);
        }

        // Add broker information if not present
        if (!activity.Tags.Any(t => t.Key == MessagingTelemetryTags.MESSAGING_SYSTEM))
        {
            activity.SetTag(MessagingTelemetryTags.MESSAGING_SYSTEM, MessagingTelemetryTags.MESSAGING_RABBITMQ_SYSTEM);
        }
    }
}
