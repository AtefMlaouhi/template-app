using MassTransit;

namespace Egma.Template.Infrastructure.Messaging;

using Egma.Technical.Abstractions.Messaging.Publisher;
using Contract.IntegrationEvents;

internal sealed class MassTransitIntegrationEventPublisher(IPublishEndpoint publishEndpoint)
    : IIntegrationEventPublisher
{
    public Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
        => publishEndpoint.Publish(integrationEvent, cancellationToken);
}
