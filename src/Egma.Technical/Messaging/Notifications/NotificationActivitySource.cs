using System.Diagnostics;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// OpenTelemetry activity constants for notification messaging.
/// Used to create and tag notification-related spans in distributed tracing.
/// </summary>
internal static class NotificationActivitySource
{
    private static readonly ActivitySource Source = new(typeof(NotificationActivitySource).Assembly.GetName().Name!);

    /// <summary>
    /// Gets the activity source for notification operations.
    /// </summary>
    public static ActivitySource Instance => Source;

    /// <summary>
    /// Creates an activity for publishing a notification.
    /// </summary>
    /// <param name="notificationType">The type of notification being published</param>
    /// <param name="destination">The destination of the notification (Internal, External, Both)</param>
    /// <returns>An activity that should be disposed when the operation completes</returns>
    public static Activity? StartPublishActivity(string notificationType, NotificationDestination destination)
    {
        var activity = Source.StartActivity($"publish {notificationType}", ActivityKind.Producer);
        if (activity != null)
        {
            activity.SetTag("messaging.system", "masstransit");
            activity.SetTag("messaging.destination", destination.ToString());
            activity.SetTag("messaging.message_type", notificationType);
        }
        return activity;
    }
}
