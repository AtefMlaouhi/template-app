using Egma.Technical.Messaging.Notifications;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Messaging.Jobs;

public partial class NotificationPublishingJob(Notifications.INotificationPublisher notificationPublisher, ILogger<NotificationPublishingJob> logger)
{
    private readonly Notifications.INotificationPublisher _notificationPublisher = notificationPublisher ?? throw new ArgumentNullException(nameof(notificationPublisher));
    private readonly ILogger<NotificationPublishingJob> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        LogStarted(_logger);

        try
        {
            // Publish first notification
            LogPublishingNotification(_logger, 1);
            await PublishNotificationAsync(1, cancellationToken);
            
            // Publish second notification
            LogPublishingNotification(_logger, 2);
            await PublishNotificationAsync(2, cancellationToken);
            
            // Publish third notification
            LogPublishingNotification(_logger, 3);
            await PublishNotificationAsync(3, cancellationToken);

            LogCompleted(_logger);
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex);
            throw;
        }
    }

    private async Task PublishNotificationAsync(int notificationNumber, CancellationToken cancellationToken)
    {
        var notification = new TestNotification
        {
            Destination = NotificationDestination.Internal
        };

        await _notificationPublisher.PublishAsync(notification, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting scheduled notification publishing job (RabbitMQ only)")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Publishing notification #{NotificationNumber} to RabbitMQ")]
    private static partial void LogPublishingNotification(ILogger logger, int notificationNumber);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduled notification publishing completed successfully - 3 messages published to RabbitMQ")]
    private static partial void LogCompleted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error during scheduled notification publishing")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    private class TestNotification : Notifications.INotification
    {
        public TestNotification()
        {
            CorrelationId = Guid.NewGuid();
            CreatedAtUtc = DateTime.UtcNow;
        }

        public Guid CorrelationId { get; }
        public DateTime CreatedAtUtc { get; }
        public NotificationDestination Destination { get; set; }
    }
}


