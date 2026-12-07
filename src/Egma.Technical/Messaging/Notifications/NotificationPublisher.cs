using MassTransit;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Implementation of the notification publishing service.
/// Routes notifications based on their destination (internal, external, or both).
/// </summary>
public sealed class NotificationPublisher : INotificationPublisher
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly IPublishEndpoint _externalPublishEndpoint;

    public NotificationPublisher(
        IPublishEndpoint publishEndpoint,
        IPublishEndpoint externalPublishEndpoint)
    {
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
        _externalPublishEndpoint = externalPublishEndpoint ?? throw new ArgumentNullException(nameof(externalPublishEndpoint));
    }

    public async Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        var tasks = new List<Task>();

        // Publish to RabbitMQ if destination is Internal or Both
        if (notification.Destination is NotificationDestination.Internal or NotificationDestination.Both)
        {
            tasks.Add(_publishEndpoint.Publish(notification, cancellationToken));
        }

        // Publish to Azure Service Bus if destination is External or Both
        if (notification.Destination is NotificationDestination.External or NotificationDestination.Both)
        {
            tasks.Add(_externalPublishEndpoint.Publish(notification, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    public async Task PublishFireAndForgetAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        var tasks = new List<Task>();

        // Publish to RabbitMQ if destination is Internal or Both (fire and forget)
        if (notification.Destination is NotificationDestination.Internal or NotificationDestination.Both)
        {
            tasks.Add(_publishEndpoint.Publish(notification, cancellationToken)
                .ContinueWith(_ => { }, TaskScheduler.Default));
        }

        // Publish to Azure Service Bus if destination is External or Both (fire and forget)
        if (notification.Destination is NotificationDestination.External or NotificationDestination.Both)
        {
            tasks.Add(_externalPublishEndpoint.Publish(notification, cancellationToken)
                .ContinueWith(_ => { }, TaskScheduler.Default));
        }

        // Wait a bit for tasks to start
        if (tasks.Count > 0)
        {
            await Task.Delay(10, cancellationToken);
        }
    }
}
