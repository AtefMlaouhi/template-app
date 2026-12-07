namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Test notification for startup demonstration.
/// </summary>
public sealed class DemoNotification : INotification
{
    /// <summary>
    /// Gets or sets the notification destination.
    /// </summary>
    public NotificationDestination Destination { get; set; }

    /// <summary>
    /// Gets the correlation ID for tracing the notification.
    /// </summary>
    public Guid CorrelationId { get; } = Guid.NewGuid();

    /// <summary>
    /// Gets the UTC timestamp when the notification was created.
    /// </summary>
    public DateTime CreatedAtUtc { get; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the demo message content.
    /// </summary>
    public required string Message { get; set; }
}
