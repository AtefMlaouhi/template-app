using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Egma.Template.Infrastructure.Database.Interceptors;

using Egma.Technical.Domain.Core.Interfaces;
using Egma.Technical.Abstractions.Messaging.DomainEvents;

[ExcludeFromCodeCoverage]
internal sealed class DomainEventPublisherInterceptor(IPublisher publisher) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context?.ChangeTracker.Entries<IHasDomainEvent>()
                .Any(entry => entry.Entity.DomainEvents.Count > 0) == true)
        {
            throw new InvalidOperationException(
                "Synchronous SaveChanges is not supported when domain events are pending. Use SaveChangesAsync instead.");
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await PublishDomainEvents(eventData, cancellationToken);
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    // Handlers may raise new events on other tracked aggregates (e.g. an aggregate reacting to the creation of another one):
    // keep dispatching until no event is left, so handlers never have to republish them themselves.
    private const int MaxDispatchRounds = 10;

    private async Task PublishDomainEvents(DbContextEventData eventData, CancellationToken cancellationToken)
    {
        if (eventData.Context is null)
        {
            return;
        }

        for (var round = 1; ; round++)
        {
            var domainEvents = CollectAndClearDomainEvents(eventData.Context);
            if (domainEvents.Count == 0)
            {
                return;
            }

            if (round > MaxDispatchRounds)
            {
                throw new InvalidOperationException(
                    $"Domain events are still being raised after {MaxDispatchRounds} dispatch rounds (possible handler loop): " +
                    string.Join(", ", domainEvents.Select(domainEvent => domainEvent.GetType().Name).Distinct()));
            }

            // In-process only: the events that must leave the process are translated into integration events
            // by Application (PublishIntegrationEventsOnDomainEvents) and published through the bus outbox.
            foreach (var domainEvent in domainEvents)
            {
                await publisher.Publish(DomainEventNotification.Create(domainEvent), cancellationToken);
            }
        }
    }

    private static List<IDomainEvent> CollectAndClearDomainEvents(DbContext context)
    {
        var entities = context.ChangeTracker
            .Entries<IHasDomainEvent>()
            .Select(entry => entry.Entity)
            .Where(entity => entity.DomainEvents.Count > 0)
            .ToList();
        var domainEvents = entities.SelectMany(entity => entity.DomainEvents).ToList();
        entities.ForEach(entity => entity.ClearDomainEvents());
        return domainEvents;
    }
}