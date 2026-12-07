using MassTransit;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Base consumer for notifications with destination flag support.
/// </summary>
/// <typeparam name="TNotification">Notification type</typeparam>
public abstract partial class NotificationConsumerBase<TNotification> : IConsumer<TNotification>
    where TNotification : class, INotification
{
    protected readonly ILogger Logger;

    protected NotificationConsumerBase(ILogger logger)
    {
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task Consume(ConsumeContext<TNotification> context)
    {
        var notification = context.Message;

        try
        {
            LogNotificationReceived(Logger, notification.CorrelationId, notification.Destination.ToString());

            await HandleNotificationAsync(notification, context.CancellationToken);

            LogNotificationProcessed(Logger, notification.CorrelationId);
        }
        catch (Exception ex)
        {
            LogNotificationProcessingError(Logger, notification.CorrelationId, ex);
            throw;
        }
    }

    /// <summary>
    /// Handles the notification. To be implemented in derived classes.
    /// </summary>
    protected abstract Task HandleNotificationAsync(TNotification notification, CancellationToken cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "📨 Notification received - CorrelationId: {CorrelationId}, Destination: {Destination}")]
    private static partial void LogNotificationReceived(ILogger logger, Guid correlationId, string destination);

    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Notification processed - CorrelationId: {CorrelationId}")]
    private static partial void LogNotificationProcessed(ILogger logger, Guid correlationId);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Error processing notification - CorrelationId: {CorrelationId}")]
    private static partial void LogNotificationProcessingError(ILogger logger, Guid correlationId, Exception exception);
}
