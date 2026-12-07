using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ErrorOr;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Demonstration hosted service that sends test notifications at application startup.
/// Sends three notifications: one internal, one external, and one to both transports.
/// </summary>
public sealed partial class NotificationStartupDemoService(
    IServiceScopeFactory serviceScopeFactory,
    ILogger<NotificationStartupDemoService> logger) : IHostedService
{
    private readonly IServiceScopeFactory _serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
    private readonly ILogger<NotificationStartupDemoService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var notificationPublisher = scope.ServiceProvider.GetRequiredService<INotificationPublisher>();

        LogDemoNotificationsStarting();

        // Send internal notification (RabbitMQ only)
        var internalResult = await SendNotificationAsync(
            notificationPublisher,
            new DemoNotification
            {
                Destination = NotificationDestination.Internal,
                Message = "Demo internal notification routed to RabbitMQ"
            },
            NotificationDestination.Internal,
            cancellationToken);

        if (internalResult.IsError)
        {
            LogNotificationFailed(NotificationDestination.Internal.ToString(), internalResult.FirstError.Description);
            return;
        }

        // Send external notification (Azure Service Bus only)
        var externalResult = await SendNotificationAsync(
            notificationPublisher,
            new DemoNotification
            {
                Destination = NotificationDestination.External,
                Message = "Demo external notification routed to Azure Service Bus"
            },
            NotificationDestination.External,
            cancellationToken);

        if (externalResult.IsError)
        {
            LogNotificationFailed(NotificationDestination.External.ToString(), externalResult.FirstError.Description);
            return;
        }

        // Send both notification (RabbitMQ and Azure Service Bus)
        var bothResult = await SendNotificationAsync(
            notificationPublisher,
            new DemoNotification
            {
                Destination = NotificationDestination.Both,
                Message = "Demo notification routed to both RabbitMQ and Azure Service Bus"
            },
            NotificationDestination.Both,
            cancellationToken);

        if (bothResult.IsError)
        {
            LogNotificationFailed(NotificationDestination.Both.ToString(), bothResult.FirstError.Description);
            return;
        }

        LogDemoNotificationsCompleted();
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task<ErrorOr<Success>> SendNotificationAsync(
        INotificationPublisher notificationPublisher,
        DemoNotification notification,
        NotificationDestination destination,
        CancellationToken cancellationToken)
    {
        try
        {
            await notificationPublisher.PublishAsync(notification, cancellationToken);
            LogNotificationSent(destination.ToString());
            return Result.Success;
        }
        catch (Exception ex)
        {
            LogNotificationSendingFailed(destination.ToString(), ex);
            return Error.Failure(
                code: "notification.send.failed",
                description: $"Failed to send {destination} notification: {ex.Message}");
        }
    }

    [LoggerMessage(
        EventId = 0,
        Level = LogLevel.Information,
        Message = "Starting demo notifications at application startup")]
    private partial void LogDemoNotificationsStarting();

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Demo {NotificationDestination} notification sent")]
    private partial void LogNotificationSent(string notificationDestination);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Information,
        Message = "Demo notifications completed")]
    private partial void LogDemoNotificationsCompleted();

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Error,
        Message = "Failed to send {NotificationDestination} notification: {ErrorDescription}")]
    private partial void LogNotificationFailed(string notificationDestination, string errorDescription);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Error,
        Message = "Error sending {NotificationDestination} notification")]
    private partial void LogNotificationSendingFailed(string notificationDestination, Exception exception);
}
