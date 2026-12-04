using MassTransit;

namespace Egma.Technical.Messaging;

using Egma.Technical.Abstractions.Messaging.Publisher;

public sealed class MassTransitIntegrationEventPublisher(IPublishEndpoint publishEndpoint)
    : IIntegrationEventPublisher
{
    public Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
        => publishEndpoint.Publish(integrationEvent, cancellationToken);
}
