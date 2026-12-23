using MassTransit;

namespace Egma.Technical.Messaging.Notifications;

// Everything goes through the outbox, hence the archive: external notifications are relayed from an ExternalBusMessage envelope.
public sealed class NotificationPublisher(IPublishEndpoint publishEndpoint) : INotificationPublisher
{
    public Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);
        return notification.Destination switch
        {
            NotificationDestination.Internal => publishEndpoint.Publish(notification, cancellationToken),
            NotificationDestination.External => publishEndpoint.Publish(ExternalBusMessage.From(notification), cancellationToken),
            NotificationDestination.Both => Task.WhenAll(
                publishEndpoint.Publish(notification, cancellationToken),
                publishEndpoint.Publish(ExternalBusMessage.From(notification), cancellationToken)),
            _ => throw new ArgumentOutOfRangeException(nameof(notification), notification.Destination, "Invalid notification destination")
        };
    }

    public async Task PublishFireAndForgetAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);
        try
        {
            await PublishAsync(notification, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Fire and forget: a publish failure must not reach the caller.
        }
    }
}
