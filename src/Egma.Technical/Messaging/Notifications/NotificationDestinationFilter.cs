using MassTransit;

namespace Egma.Technical.Messaging.Notifications;

/// <summary>
/// Filter for notification consumers that validates the destination flag.
/// </summary>
public sealed class NotificationDestinationFilter<T> : IFilter<ConsumeContext<T>>
    where T : class, INotification
{
    private readonly NotificationDestination _expectedDestination;

    /// <summary>
    /// Creates a new filter with an expected destination.
    /// </summary>
    /// <param name="expectedDestination">Expected destination (Internal or External)</param>
    public NotificationDestinationFilter(NotificationDestination expectedDestination)
    {
        if (expectedDestination is NotificationDestination.Both)
            throw new ArgumentException("Filter must specify Internal or External, not Both", nameof(expectedDestination));

        _expectedDestination = expectedDestination;
    }

    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        var notification = context.Message;

        // Allow if:
        // 1. Destination exactly matches the expected destination
        // 2. Destination is Both (applies to all)
        if (notification.Destination == _expectedDestination || notification.Destination == NotificationDestination.Both)
        {
            await next.Send(context);
        }
        else
        {
            throw new InvalidOperationException(
                $"Notification destined for {notification.Destination} cannot be processed by consumer expecting {_expectedDestination}");
        }
    }

    public void Probe(ProbeContext context)
    {
        context.CreateFilterScope("notification-destination-filter")
            .Add("expectedDestination", _expectedDestination.ToString());
    }
}
