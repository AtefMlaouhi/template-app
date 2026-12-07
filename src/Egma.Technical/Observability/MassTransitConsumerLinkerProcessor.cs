using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Egma.Technical.Observability;

/// <summary>
/// Processor that links MassTransit consumer spans to Azure Service Bus communication.
/// Creates a clear visual chain: Publish → Consumer → Send to Azure Bus in distributed traces.
/// </summary>
internal sealed class MassTransitConsumerLinkerProcessor : BaseProcessor<Activity>
{
    public override void OnStart(Activity data)
    {
        // Link consumer activities to current activity if not already linked
        if (data.OperationName.Contains("consume", StringComparison.OrdinalIgnoreCase) ||
            data.OperationName.Contains("route", StringComparison.OrdinalIgnoreCase))
        {
            LinkToCurrentActivity(data);
            
            // Enrich consumer span with messaging information
            if (!data.Tags.Any(t => t.Key == MessagingTelemetryTags.MESSAGING_OPERATION))
            {
                data.SetTag(MessagingTelemetryTags.MESSAGING_OPERATION, MessagingTelemetryTags.NOTIFICATION_OPERATION_ROUTE);
            }
        }
    }

    public override void OnEnd(Activity data)
    {
        // Ensure all routing/consumer operations show Azure communication
        if (data.OperationName.Contains("route", StringComparison.OrdinalIgnoreCase) ||
            data.Tags.Any(t => t.Key == MessagingTelemetryTags.MESSAGING_OPERATION && 
                               t.Value?.ToString() == MessagingTelemetryTags.NOTIFICATION_OPERATION_ROUTE))
        {
            EnsureAzureServiceBusInfo(data);
        }
    }

    private static void LinkToCurrentActivity(Activity activity)
    {
        var current = Activity.Current;
        if (current != null && current.Id != activity.Id && !activity.Links.Any())
        {
            activity.AddLink(new ActivityLink(current.Context));
        }
    }

    private static void EnsureAzureServiceBusInfo(Activity activity)
    {
        if (!activity.Tags.Any(t => t.Key == MessagingTelemetryTags.MESSAGING_SYSTEM))
        {
            activity.SetTag(MessagingTelemetryTags.MESSAGING_SYSTEM, MessagingTelemetryTags.MESSAGING_AZUREBUS_SYSTEM);
        }

        if (!activity.Tags.Any(t => t.Key == MessagingTelemetryTags.MESSAGING_AZUREBUS_ENDPOINT))
        {
            activity.SetTag(MessagingTelemetryTags.MESSAGING_AZUREBUS_ENDPOINT, "sb://localhost");
        }

        if (!activity.Tags.Any(t => t.Key == "rpc.system"))
        {
            activity.SetTag("rpc.system", "rest");
        }
    }
}
