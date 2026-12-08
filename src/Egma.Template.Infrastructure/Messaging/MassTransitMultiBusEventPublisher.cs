using MassTransit;
using Egma.Technical.Abstractions.Messaging;
using Egma.Technical.Abstractions.Messaging.Publisher;

namespace Egma.Template.Infrastructure.Messaging;

/// <summary>
/// MassTransit event publisher supporting multiple bus destinations (MultiBus pattern).
/// Routes events to either RabbitMQ (internal) or Azure Service Bus (external) based on the specified destination.
/// </summary>
public sealed class MassTransitMultiBusEventPublisher(
    IPublishEndpoint rabbitMqEndpoint,
    IPublishEndpoint azureBusEndpoint) : IIntegrationEventPublisher
{
    /// <summary>
    /// Publishes an integration event using the default bus (RabbitMQ/Internal).
    /// For backward compatibility with single-bus implementations.
    /// </summary>
    public Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
        => PublishAsync(integrationEvent, EventDestination.Internal, cancellationToken);

    /// <summary>
    /// Publishes an integration event to the specified destination.
    /// </summary>
    /// <param name="integrationEvent">The event to publish.</param>
    /// <param name="destination">Internal (RabbitMQ), External (Azure Service Bus), or Both.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        EventDestination destination,
        CancellationToken cancellationToken)
        where TIntegrationEvent : class, IIntegrationEventMarker
    {
        return destination switch
        {
            EventDestination.Internal =>
                // Publish to RabbitMQ for internal communication
                rabbitMqEndpoint.Publish(integrationEvent, cancellationToken),

            EventDestination.External =>
                // Publish to Azure Service Bus for external integration
                azureBusEndpoint.Publish(integrationEvent, cancellationToken),

            EventDestination.Both =>
                // Publish to both RabbitMQ and Azure Service Bus
                Task.WhenAll(
                    rabbitMqEndpoint.Publish(integrationEvent, cancellationToken),
                    azureBusEndpoint.Publish(integrationEvent, cancellationToken)),

            _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, "Invalid event destination")
        };
    }
}
