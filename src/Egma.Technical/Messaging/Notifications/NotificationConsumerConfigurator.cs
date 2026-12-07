using MassTransit;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Implementation of the configurator for registering notification consumers.
/// </summary>
public sealed partial class NotificationConsumerConfigurator : INotificationConsumerConfigurator
{
    private readonly IBusRegistrationConfigurator _configurator;
    private readonly ILogger<NotificationConsumerConfigurator> _logger;

    public NotificationConsumerConfigurator(
        IBusRegistrationConfigurator configurator,
        ILogger<NotificationConsumerConfigurator> logger)
    {
        _configurator = configurator ?? throw new ArgumentNullException(nameof(configurator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void RegisterConsumer<TConsumer, TNotification>(
        string? internalQueueName = null,
        string? externalQueueName = null)
        where TConsumer : class, IConsumer<TNotification>
        where TNotification : class, INotification
    {
        ArgumentNullException.ThrowIfNull(typeof(TConsumer));
        ArgumentNullException.ThrowIfNull(typeof(TNotification));

        var consumerName = typeof(TConsumer).Name;
        var notificationName = typeof(TNotification).Name;

        // Register the consumer
        _configurator.AddConsumer<TConsumer>();

        LogConsumerRegistered(_logger, consumerName, notificationName);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Consumer {ConsumerName} registered for notification {NotificationName}")]
    private static partial void LogConsumerRegistered(ILogger logger, string consumerName, string notificationName);
}
