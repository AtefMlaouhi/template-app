namespace Egma.Template.Contract.IntegrationEvents;

using Egma.Technical.Abstractions.Messaging.Publisher;

/// <summary>
/// Message published on the bus (RabbitMQ) for other processes. Unlike domain events, integration events are stable
/// contracts made of primitive types only: never expose domain entities or value objects here.
/// </summary>
public interface IIntegrationEvent : IIntegrationEventMarker
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}

public abstract record IntegrationEvent : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();

    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}
