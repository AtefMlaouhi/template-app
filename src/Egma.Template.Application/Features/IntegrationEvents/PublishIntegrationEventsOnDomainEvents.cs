namespace Egma.Template.Application.Features.IntegrationEvents;

using Egma.Technical.Abstractions.Messaging.DomainEvents;
using Egma.Technical.Abstractions.Messaging.Publisher;
using Contract.IntegrationEvents;
using Domain.Items.Events;
using Egma.Technical.Abstractions.Messaging;

/// <summary>
/// Single place deciding which domain events leave the process, and in which shape. Published through the MassTransit
/// bus outbox, so atomically with the save. Runs after the business handlers of the same event.
/// </summary>
[DomainEventHandlerOrder(DomainEventHandlerOrderAttribute.IntegrationEvents)]
internal sealed class PublishIntegrationEventsOnDomainEvents(IIntegrationEventPublisher publisher) :
    IDomainEventHandler<ItemCreated>,
    IDomainEventHandler<ItemUpdated>,
    IDomainEventHandler<ItemDeleted>
{
    public async Task Handle(ItemCreated domainEvent, CancellationToken cancellationToken)
    {
        var @event = new ItemCreatedIntegrationEvent(domainEvent.ItemId.Value, domainEvent.Name);
        
        await publisher.PublishAsync(@event, cancellationToken);
        await publisher.PublishAsync(@event, EventDestination.External, cancellationToken);
        await publisher.PublishAsync(@event, EventDestination.Both, cancellationToken);
    }

    public Task Handle(ItemUpdated domainEvent, CancellationToken cancellationToken)
        => publisher.PublishAsync(new ItemUpdatedIntegrationEvent(domainEvent.ItemId.Value, domainEvent.Name), cancellationToken);

    public Task Handle(ItemDeleted domainEvent, CancellationToken cancellationToken)
        => publisher.PublishAsync(new ItemDeletedIntegrationEvent(domainEvent.ItemId.Value), cancellationToken);
}
