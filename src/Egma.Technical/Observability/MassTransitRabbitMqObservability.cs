using System.Diagnostics;

namespace Egma.Technical.Observability;

internal static class MassTransitRabbitMqObservability
{
    private const string MassTransitSourceName = "MassTransit";
    private const string RabbitMqClientSourceName = "RabbitMQ.Client";

    internal static ActivityListener AddMassTransitRabbitMqObservability()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => 
                source.Name == MassTransitSourceName || 
                source.Name == RabbitMqClientSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };

        listener.ActivityStarted = activity =>
        {
            if (activity.Source.Name == MassTransitSourceName)
                EnrichMassTransitActivity(activity);
            else if (activity.Source.Name == RabbitMqClientSourceName)
                EnrichRabbitMqActivity(activity);
        };

        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static void EnrichMassTransitActivity(Activity activity)
    {
        // Extract operation type from activity name or operation field
        var operationName = activity.OperationName?.ToLowerInvariant() ?? "unknown";
        
        // Set common messaging tags
        activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.RABBITMQ);
        activity.SetTag(ObservabilityConstants.MESSAGING_SYSTEM, ObservabilityConstants.RABBITMQ);
        activity.SetTag("messaging.transport", "RabbitMQ");
        
        // Determine operation type from activity name
        if (operationName.Contains("send"))
        {
            activity.SetTag("messaging.operation", "send");
        }
        else if (operationName.Contains("publish"))
        {
            activity.SetTag("messaging.operation", "publish");
        }
        else if (operationName.Contains("consume"))
        {
            activity.SetTag("messaging.operation", "consume");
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

    private static void EnrichRabbitMqActivity(Activity activity)
    {
        // Mark as RabbitMQ peer service
        activity.SetTag(ObservabilityConstants.PEER_SERVICE, ObservabilityConstants.RABBITMQ);
        activity.SetTag(ObservabilityConstants.MESSAGING_SYSTEM, "amqp");
        activity.SetTag("messaging.transport", "RabbitMQ");
        
        // Extract queue/exchange information if available
        if (activity.Tags != null)
        {
            var queueTag = activity.Tags.FirstOrDefault(t => t.Key.Contains("queue") || t.Key.Contains("routing")).Value;
            if (queueTag != null)
                activity.SetTag("messaging.rabbitmq.destination", queueTag);
        }
    }
}



