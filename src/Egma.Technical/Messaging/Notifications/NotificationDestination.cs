namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Destination flag for MassTransit notifications.
/// </summary>
public enum NotificationDestination
{
    /// <summary>
    /// Internal notification passed through RabbitMQ.
    /// </summary>
    Internal = 0,

    /// <summary>
    /// External notification passed through Azure Service Bus.
    /// </summary>
    External = 1,

    /// <summary>
    /// Notification sent on both transports (RabbitMQ and Azure Service Bus).
    /// </summary>
    Both = 2
}
