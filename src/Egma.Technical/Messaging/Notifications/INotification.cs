namespace Egma.Technical.Messaging.Notifications;

public interface INotification
{
    NotificationDestination Destination { get; set; }

    Guid CorrelationId { get; }

    DateTime CreatedAtUtc { get; }
}
