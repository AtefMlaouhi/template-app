using System.Diagnostics;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Egma.Technical.Messaging.Notifications;

namespace Egma.Technical.Messaging.External;

/// <summary>
/// Implementation of external notification sender using Azure Service Bus.
/// Sends notifications to Azure Service Bus queue.
/// </summary>
public sealed partial class AzureServiceBusNotificationSender(
    string connectionString,
    string queueName,
    ILogger<AzureServiceBusNotificationSender> logger) : IExternalNotificationSender
{
    private readonly string _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
    private readonly string _queueName = queueName ?? throw new ArgumentNullException(nameof(queueName));
    private readonly ILogger<AzureServiceBusNotificationSender> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task SendAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, Notifications.INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        var notificationType = typeof(TNotification).Name;
        using var activity = new Activity("send-to-azure-servicebus").Start();
        if (activity != null)
        {
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_SYSTEM, Observability.MessagingTelemetryTags.MESSAGING_AZUREBUS_SYSTEM);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_AZUREBUS_QUEUE, _queueName);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_MESSAGE_TYPE, notificationType);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_OPERATION, Observability.MessagingTelemetryTags.NOTIFICATION_OPERATION_SEND);
            activity.SetTag(Observability.MessagingTelemetryTags.MESSAGING_AZUREBUS_ENDPOINT, "sb://localhost");
            activity.SetTag(Observability.MessagingTelemetryTags.SERVER_ADDRESS, "localhost");
        }

        try
        {
            await using var client = new ServiceBusClient(_connectionString);
            var sender = client.CreateSender(_queueName);
            
            var messageBody = JsonSerializer.Serialize(notification);
            var message = new ServiceBusMessage(messageBody)
            {
                ContentType = "application/json",
                Subject = notificationType
            };

            await sender.SendMessageAsync(message, cancellationToken);
            
            LogExternalNotificationSent(notificationType);
        }
        catch (Exception ex)
        {
            LogExternalNotificationSendingFailed(notificationType, ex);
            if (activity != null)
            {
                activity.SetTag(Observability.MessagingTelemetryTags.ERROR_ATTRIBUTE, true);
                activity.SetTag(Observability.MessagingTelemetryTags.ERROR_TYPE, ex.GetType().Name);
            }
            throw;
        }
    }

    [LoggerMessage(
        EventId = 0,
        Level = LogLevel.Information,
        Message = "External notification of type '{NotificationType}' sent to Azure Service Bus")]
    private partial void LogExternalNotificationSent(string notificationType);

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Failed to send external notification of type '{NotificationType}' to Azure Service Bus")]
    private partial void LogExternalNotificationSendingFailed(string notificationType, Exception exception);
}

