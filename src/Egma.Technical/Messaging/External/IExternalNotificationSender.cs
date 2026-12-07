namespace Egma.Technical.Messaging.External;

/// <summary>
/// Sends notifications to Azure Service Bus.
/// Used internally by MassTransit consumers to route external notifications.
/// </summary>
public interface IExternalNotificationSender
{
    /// <summary>
    /// Sends a notification to Azure Service Bus asynchronously.
    /// </summary>
    /// <typeparam name="TNotification">Type of notification</typeparam>
    /// <param name="notification">Notification to send</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task representing the asynchronous operation</returns>
    Task SendAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : class, Notifications.INotification;
}
