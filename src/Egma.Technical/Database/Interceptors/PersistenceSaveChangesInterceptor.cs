using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Egma.Technical.Database.Interceptors;

using Egma.Technical.Abstractions.Messaging.DomainEvents;
using Egma.Technical.Domain.Core.Interfaces;
using Egma.Technical.Extensions;

[ExcludeFromCodeCoverage]
public sealed class PersistenceSaveChangesInterceptor(
    IHttpContextAccessor httpContextAccessor,
    TimeProvider timeProvider,
    IPublisher publisher) : SaveChangesInterceptor
{
    private const int MaxDispatchRounds = 10;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        UpdateEntities(eventData.Context?.ChangeTracker);
        if (eventData.Context?.ChangeTracker.Entries<IHasDomainEvent>()
                .Any(entry => entry.Entity.DomainEvents.Count > 0) == true)
        {
            throw new InvalidOperationException(
                "Synchronous SaveChanges is not supported when domain events are pending. Use SaveChangesAsync instead.");
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        UpdateEntities(eventData.Context?.ChangeTracker);
        await PublishDomainEvents(eventData, cancellationToken);
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void UpdateEntities(ChangeTracker? changeTracker)
    {
        if (changeTracker is null)
        {
            return;
        }

        foreach (var entry in changeTracker.Entries<IAuditable>().Select(entry => entry))
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = timeProvider.GetUtcNow().UtcDateTime;
                    entry.Entity.CreatedBy = GetUserId();
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedBy = GetUserId();
                    entry.Entity.UpdatedOn = timeProvider.GetUtcNow().UtcDateTime;
                    break;
            }
        }

        foreach (var entity in changeTracker.Entries<IDeletable>()
                     .Where(entry => entry.State == EntityState.Modified)
                     .Select(entry => entry.Entity))
        {
            if (entity.IsDeleted)
            {
                entity.DeletedAt = timeProvider.GetUtcNow().UtcDateTime;
                entity.DeletedBy = GetUserId();
            }
        }
    }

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

    private string GetUserId() => httpContextAccessor.GetUserIdOrDefault();
}
