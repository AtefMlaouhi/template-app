namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Base interface for notifications with destination flag support.
/// </summary>
public interface INotification
{
    /// <summary>
    /// Gets or sets the notification destination.
    /// </summary>
    NotificationDestination Destination { get; set; }

    /// <summary>
    /// Gets the correlation ID for tracing the notification.
    /// </summary>
    Guid CorrelationId { get; }

    /// <summary>
    /// Gets the UTC timestamp when the notification was created.
    /// </summary>
    DateTime CreatedAtUtc { get; }
}
