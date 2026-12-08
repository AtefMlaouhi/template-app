using Microsoft.Extensions.Logging;
using Egma.Technical.Messaging.Notifications;

namespace Egma.Technical.Messaging.Jobs;

/// <summary>
/// Hangfire job that publishes notifications every 10 minutes to RabbitMQ only.
/// This job is used for observability testing and monitoring message flows through RabbitMQ.
/// No consumers are configured, so messages are published but not consumed.
/// </summary>
public class NotificationPublishingJob
{
    private readonly Notifications.INotificationPublisher _notificationPublisher;
    private readonly ILogger<NotificationPublishingJob> _logger;

    public NotificationPublishingJob(Notifications.INotificationPublisher notificationPublisher, ILogger<NotificationPublishingJob> logger)
    {
        _notificationPublisher = notificationPublisher ?? throw new ArgumentNullException(nameof(notificationPublisher));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Publishes three test notifications to RabbitMQ (internal destination only).
    /// Executes every 10 minutes via Hangfire scheduler.
    /// Messages are not consumed - they are published for observability monitoring only.
    /// </summary>
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting scheduled notification publishing job (RabbitMQ only)");

        try
        {
            // Publish first notification
            _logger.LogInformation("Publishing notification #1 to RabbitMQ");
            await PublishNotificationAsync(1, cancellationToken);
            
            // Publish second notification
            _logger.LogInformation("Publishing notification #2 to RabbitMQ");
            await PublishNotificationAsync(2, cancellationToken);
            
            // Publish third notification
            _logger.LogInformation("Publishing notification #3 to RabbitMQ");
            await PublishNotificationAsync(3, cancellationToken);

            _logger.LogInformation("Scheduled notification publishing completed successfully - 3 messages published to RabbitMQ");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during scheduled notification publishing");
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

    /// <summary>
    /// Test notification for publishing through RabbitMQ only.
    /// </summary>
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


