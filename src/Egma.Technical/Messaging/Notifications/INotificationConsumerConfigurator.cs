using MassTransit;

namespace Egma.Technical.Messaging.Notifications;

public interface INotificationConsumerConfigurator
{
    /// <typeparam name="TConsumer">Consumer type</typeparam>
    /// <typeparam name="TNotification">Notification type</typeparam>
    /// <param name="internalQueueName">RabbitMQ queue name for internal notifications</param>
    /// <param name="externalQueueName">Azure Service Bus queue name for external notifications</param>
    void RegisterConsumer<TConsumer, TNotification>(
        string? internalQueueName = null,
        string? externalQueueName = null)
        where TConsumer : class, IConsumer<TNotification>
        where TNotification : class, INotification;
}
