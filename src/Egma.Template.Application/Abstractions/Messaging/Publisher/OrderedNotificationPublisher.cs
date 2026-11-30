using System.Collections.Concurrent;
using System.Reflection;

namespace Egma.Template.Application.Abstractions.Messaging.Publisher;

using DomainEvents;

/// <summary>
/// Runs notification handlers one after the other, in an explicit and deterministic order:
/// <see cref="DomainEventHandlerOrderAttribute"/>, then handler type full name.
/// </summary>
internal sealed class OrderedNotificationPublisher : INotificationPublisher
{
    private static readonly ConcurrentDictionary<Type, int> Orders = new();

    public async Task Publish(IEnumerable<NotificationHandlerExecutor> handlerExecutors, INotification notification, CancellationToken cancellationToken)
    {
        var orderedExecutors = handlerExecutors
            .OrderBy(executor => OrderOf(executor.HandlerInstance.GetType()))
            .ThenBy(executor => executor.HandlerInstance.GetType().FullName, StringComparer.Ordinal);

        foreach (var executor in orderedExecutors)
        {
            await executor.HandlerCallback(notification, cancellationToken);
        }
    }

    private static int OrderOf(Type handlerType)
        => Orders.GetOrAdd(handlerType, type => type.GetCustomAttribute<DomainEventHandlerOrderAttribute>()?.Order ?? 0);
}
