using System.Diagnostics;

namespace Egma.Technical.Observability;

internal static class MassTransitAzureServiceBusObservability
{
    private const string MassTransitSourceName = "MassTransit";
    private const string AzureMessagingSourceName = "Azure.Messaging.ServiceBus";

    internal static ActivityListener AddMassTransitAzureServiceBusObservability()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => 
                source.Name == MassTransitSourceName || 
                source.Name == AzureMessagingSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };

        listener.ActivityStarted = activity =>
        {
            if (activity.Source.Name == MassTransitSourceName)
                EnrichMassTransitActivity(activity);
            else if (activity.Source.Name == AzureMessagingSourceName)
                EnrichAzureServiceBusActivity(activity);
        };

        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static void EnrichMassTransitActivity(Activity activity)
    {
        // Extract operation type from activity name or operation field
        var operationName = activity.OperationName?.ToLowerInvariant() ?? "unknown";
        
        // Set common messaging tags for Azure Service Bus
        activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.AZURE_SERVICE_BUS);
        activity.SetTag(ObservabilityConstants.MESSAGING_SYSTEM, ObservabilityConstants.AZURE_SERVICE_BUS);
        activity.SetTag("messaging.transport", "Azure Service Bus");
        
        // Determine operation type from activity name
        if (operationName.Contains("send"))
        {
            activity.SetTag("messaging.operation", "send");
        }
        else if (operationName.Contains("publish"))
        {
            activity.SetTag("messaging.operation", "publish");
        }
        else if (operationName.Contains("consume") || operationName.Contains("receive"))
        {
            activity.SetTag("messaging.operation", "receive");
        }

        // Extract message type if available in tags
        if (activity.Tags != null)
        {
            var existingMessageType = activity.Tags.FirstOrDefault(t => t.Key == "messaging.message_type").Value;
            if (existingMessageType == null && activity.Tags.Any(t => t.Key.Contains("message")))
            {
                // Try to extract from other tags
                var messageTag = activity.Tags.FirstOrDefault(t => t.Key.Contains("type") || t.Key.Contains("message"));
                if (messageTag.Value != null)
                    activity.SetTag("messaging.message_type", messageTag.Value);
            }
        }
    }

    private static void EnrichAzureServiceBusActivity(Activity activity)
    {
        // Mark as Azure Service Bus peer service
        activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.AZURE_SERVICE_BUS);
        activity.SetTag(ObservabilityConstants.MESSAGING_SYSTEM, "azure_service_bus");
        activity.SetTag("messaging.transport", "Azure Service Bus");
        
        // Extract topic/queue/subscription information if available
        if (activity.Tags != null)
        {
            var entityTag = activity.Tags.FirstOrDefault(t => t.Key.Contains("entity") || t.Key.Contains("queue") || t.Key.Contains("topic")).Value;
            if (entityTag != null)
                activity.SetTag("messaging.azure_service_bus.destination", entityTag);

            var subscriptionTag = activity.Tags.FirstOrDefault(t => t.Key.Contains("subscription")).Value;
            if (subscriptionTag != null)
                activity.SetTag("messaging.azure_service_bus.subscription", subscriptionTag);
        }
    }
}
