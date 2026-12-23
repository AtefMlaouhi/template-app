using MassTransit;

namespace Egma.Technical.Messaging;

using Egma.Technical.Abstractions.Messaging;
using Egma.Technical.Abstractions.Messaging.Publisher;

public sealed class MassTransitIntegrationEventPublisher(IPublishEndpoint publishEndpoint)
    : IIntegrationEventPublisher
{
    public Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
        => publishEndpoint.Publish(integrationEvent, cancellationToken);

    // Everything goes through the outbox, hence the archive: external messages are relayed from an ExternalBusMessage envelope.
    public Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        EventDestination destination,
        CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
        => destination switch
        {
            EventDestination.Internal => publishEndpoint.Publish(integrationEvent, cancellationToken),
            EventDestination.External => publishEndpoint.Publish(ExternalBusMessage.From(integrationEvent), cancellationToken),
            EventDestination.Both => Task.WhenAll(
                publishEndpoint.Publish(integrationEvent, cancellationToken),
                publishEndpoint.Publish(ExternalBusMessage.From(integrationEvent), cancellationToken)),
            _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, "Invalid event destination")
        };
}
