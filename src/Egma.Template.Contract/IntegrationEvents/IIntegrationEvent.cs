namespace Egma.Template.Contract.IntegrationEvents;

using Egma.Technical.Abstractions.Messaging.Publisher;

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
