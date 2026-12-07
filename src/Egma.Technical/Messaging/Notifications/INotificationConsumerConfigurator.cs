using MassTransit;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Configurator for registering notification consumers with destination support.
/// </summary>
public interface INotificationConsumerConfigurator
{
    /// <summary>
    /// Registers a consumer for a specific notification.
    /// </summary>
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
