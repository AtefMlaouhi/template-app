using MassTransit;
using Microsoft.Extensions.DependencyInjection;

namespace Egma.Template.Infrastructure.Messaging;

using Technical.Messaging.Notifications;

/// <summary>
/// Factory for creating NotificationPublisher with proper bus endpoint resolution.
/// Handles MultiBus pattern where RabbitMQ is for internal and Azure Service Bus is for external.
/// </summary>
internal sealed class NotificationPublisherFactory : INotificationPublisher
{
    private readonly IPublishEndpoint _internalEndpoint;
    private readonly IPublishEndpoint _externalEndpoint;

    private NotificationPublisherFactory(IPublishEndpoint internalEndpoint, IPublishEndpoint externalEndpoint)
    {
        _internalEndpoint = internalEndpoint ?? throw new ArgumentNullException(nameof(internalEndpoint));
        _externalEndpoint = externalEndpoint ?? throw new ArgumentNullException(nameof(externalEndpoint));
    }

    public static INotificationPublisher Create(IServiceProvider provider)
    {
        // Get the default RabbitMQ endpoint for internal notifications
        var internalEndpoint = provider.GetRequiredService<IPublishEndpoint>();

        // Try to get the Azure Service Bus endpoint for external notifications
        IPublishEndpoint externalEndpoint;
        try
        {
            var azureBusType = typeof(IAzureBus);
            // IScopedBus<T> is a MassTransit type for accessing specific bus instances
            var scopedBusType = Type.GetType("MassTransit.IScopedBus`1")?.MakeGenericType(azureBusType);
            if (scopedBusType != null)
            {
                var azureBus = provider.GetService(scopedBusType);
                externalEndpoint = (IPublishEndpoint?)azureBus ?? internalEndpoint;
            }
            else
            {
                externalEndpoint = internalEndpoint;
            }
        }
        catch
        {
            // Fall back to internal endpoint if Azure bus is not available
            externalEndpoint = internalEndpoint;
        }

        return new NotificationPublisherFactory(internalEndpoint, externalEndpoint);
    }

    public Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        var tasks = new List<Task>();

        // Publish to RabbitMQ if destination is Internal or Both
        if (notification.Destination is NotificationDestination.Internal or NotificationDestination.Both)
        {
            tasks.Add(_internalEndpoint.Publish(notification, cancellationToken));
        }

        // Publish to Azure Service Bus if destination is External or Both
        if (notification.Destination is NotificationDestination.External or NotificationDestination.Both)
        {
            tasks.Add(_externalEndpoint.Publish(notification, cancellationToken));
        }

        return Task.WhenAll(tasks);
    }

    public async Task PublishFireAndForgetAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        var tasks = new List<Task>();

        // Publish to RabbitMQ if destination is Internal or Both (fire and forget)
        if (notification.Destination is NotificationDestination.Internal or NotificationDestination.Both)
        {
            tasks.Add(_internalEndpoint.Publish(notification, cancellationToken)
                .ContinueWith(_ => { }, TaskScheduler.Default));
        }

        // Publish to Azure Service Bus if destination is External or Both (fire and forget)
        if (notification.Destination is NotificationDestination.External or NotificationDestination.Both)
        {
            tasks.Add(_externalEndpoint.Publish(notification, cancellationToken)
                .ContinueWith(_ => { }, TaskScheduler.Default));
        }

        // Wait a bit for tasks to start
        if (tasks.Count > 0)
        {
            await Task.Delay(10, cancellationToken);
        }
    }
}
