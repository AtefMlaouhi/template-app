namespace Egma.Technical.Abstractions.Messaging.Publisher;

public interface IIntegrationEventPublisher
{
    Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker;

    /// <summary>
    /// Publishes an integration event to a specific destination (internal, external, or both).
    /// </summary>
    /// <typeparam name="TIntegrationEvent">The event type.</typeparam>
    /// <param name="integrationEvent">The event instance.</param>
    /// <param name="destination">The destination: Internal (RabbitMQ), External (Azure Service Bus), or Both.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        EventDestination destination,
        CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker;
}

