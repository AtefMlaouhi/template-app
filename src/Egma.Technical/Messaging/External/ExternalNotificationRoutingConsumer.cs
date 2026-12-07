using System.Diagnostics;
using MassTransit;
using Egma.Technical.Messaging.Notifications;

namespace Egma.Technical.Messaging.External;

/// <summary>
/// MassTransit consumer that routes external notifications to Azure Service Bus.
/// Processes notifications with External or Both destination flags.
/// </summary>
public sealed class ExternalNotificationRoutingConsumer(
    IExternalNotificationSender externalSender) : IConsumer<Notifications.INotification>
{
    private readonly IExternalNotificationSender _externalSender = externalSender ?? throw new ArgumentNullException(nameof(externalSender));

    public async Task Consume(ConsumeContext<Notifications.INotification> context)
    {
        var notification = context.Message;

        if (notification.Destination is NotificationDestination.External or NotificationDestination.Both)
        {
            var notificationType = notification.GetType().Name;
            using var activity = Activity.Current?.Source.StartActivity($"route {notificationType} to azurebus", ActivityKind.Internal);
            if (activity != null)
            {
                activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_SYSTEM, Observability.MessagingTelemetryTags.MESSAGING_AZUREBUS_SYSTEM);
                activity.SetTag(Observability.MessagingTelemetryTags.NOTIFICATION_DESTINATION, Observability.MessagingTelemetryTags.DESTINATION_EXTERNAL);
                activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_MESSAGE_TYPE, notificationType);
                activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_OPERATION, Observability.MessagingTelemetryTags.NOTIFICATION_OPERATION_ROUTE);
                activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_AZUREBUS_QUEUE, "queue.1");
            }
            
            await _externalSender.SendAsync(notification, context.CancellationToken);
        }
    }
}

