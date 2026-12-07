using System.Diagnostics;
using MassTransit;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Implementation of the notification publishing service.
/// Publishes all notifications through MassTransit which handles routing based on destination.
/// Internal notifications go through RabbitMQ, external through Azure Service Bus via dedicated consumer.
/// All notifications pass through the outbox pattern for reliability.
/// </summary>
public sealed class NotificationPublisher(IPublishEndpoint publishEndpoint) : INotificationPublisher
{
    private readonly IPublishEndpoint _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));

    public async Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);
        
        var notificationType = typeof(TNotification).Name;
        var destination = notification.Destination;
        
        using var activity = NotificationActivitySource.Instance.StartActivity($"publish {notificationType}", ActivityKind.Producer);
        if (activity != null)
        {
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_SYSTEM, Observability.MessagingTelemetryTags.MESSAGING_RABBITMQ_SYSTEM);
            activity.SetTag(Observability.MessagingTelemetryTags.NOTIFICATION_DESTINATION, destination.ToString());
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_MESSAGE_TYPE, notificationType);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_OPERATION, Observability.MessagingTelemetryTags.NOTIFICATION_OPERATION_PUBLISH);
            activity.SetTag(Observability.MessagingTelemetryTags.SERVER_ADDRESS, "localhost");
            activity.SetTag(Observability.MessagingTelemetryTags.SERVER_PORT, 5672);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_RABBITMQ_EXCHANGE, $"E_{notificationType}");
        }
        
        await _publishEndpoint.Publish(notification, cancellationToken);
    }

    public async Task PublishFireAndForgetAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);
        
        var notificationType = typeof(TNotification).Name;
        var destination = notification.Destination;
        
        using var activity = NotificationActivitySource.Instance.StartActivity($"publish {notificationType}", ActivityKind.Producer);
        if (activity != null)
        {
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_SYSTEM, Observability.MessagingTelemetryTags.MESSAGING_RABBITMQ_SYSTEM);
            activity.SetTag(Observability.MessagingTelemetryTags.NOTIFICATION_DESTINATION, destination.ToString());
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_MESSAGE_TYPE, notificationType);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_OPERATION, Observability.MessagingTelemetryTags.NOTIFICATION_OPERATION_PUBLISH);
            activity.SetTag(Observability.MessagingTelemetryTags.SERVER_ADDRESS, "localhost");
            activity.SetTag(Observability.MessagingTelemetryTags.SERVER_PORT, 5672);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_RABBITMQ_EXCHANGE, $"E_{notificationType}");
        }
        
        _ = _publishEndpoint.Publish(notification, cancellationToken)
            .ContinueWith(_ => { }, TaskScheduler.Default);
        
        await Task.Delay(10, cancellationToken);
    }
}

