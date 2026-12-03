using System.Collections.Concurrent;

namespace Egma.Technical.Abstractions.Messaging.DomainEvents;

using Egma.Technical.Domain.Core.Interfaces;

/// <summary>
/// Adapts a domain event to MediatR, so the domain does not depend on MediatR.
/// </summary>
public sealed record DomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent) : INotification
    where TDomainEvent : IDomainEvent;

public static class DomainEventNotification
{
    private static readonly ConcurrentDictionary<Type, Func<IDomainEvent, INotification>> Factories = new();

    /// <summary>Wraps <paramref name="domainEvent"/> using its runtime type, so handlers of the concrete event are reached.</summary>
    public static INotification Create(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return Factories.GetOrAdd(domainEvent.GetType(), CreateFactory)(domainEvent);
    }

    private static Func<IDomainEvent, INotification> CreateFactory(Type domainEventType)
    {
        var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEventType);
        return domainEvent => (INotification)Activator.CreateInstance(notificationType, domainEvent)!;
    }
}
