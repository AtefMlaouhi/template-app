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

    public Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        EventDestination destination,
        CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
    {
        // The single-bus implementation publishes to RabbitMQ regardless of destination
        // For true multi-destination support, use MassTransitMultiBusEventPublisher
        return destination switch
        {
            EventDestination.Internal or EventDestination.Both =>
                publishEndpoint.Publish(integrationEvent, cancellationToken),

            EventDestination.External =>
                // External destination not supported in single-bus mode
                throw new NotSupportedException(
                    "External event destination requires MultiBus configuration. " +
                    "Use MassTransitMultiBusEventPublisher instead."),

            _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, "Invalid event destination")
        };
    }
}

