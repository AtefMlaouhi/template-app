namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Service for publishing notifications with routing based on destination.
/// </summary>
public interface INotificationPublisher
{
    /// <summary>
    /// Publishes a notification respecting its destination flag.
    /// </summary>
    /// <param name="notification">The notification to publish</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification;

    /// <summary>
    /// Publishes a notification in fire-and-forget mode.
    /// </summary>
    /// <param name="notification">The notification to publish</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task PublishFireAndForgetAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification;
}
