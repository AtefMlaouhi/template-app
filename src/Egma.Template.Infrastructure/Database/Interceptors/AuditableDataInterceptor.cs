using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;


namespace Egma.Template.Infrastructure.Database.Interceptors;

using Egma.Technical.Extensions;
using Egma.Technical.Domain.Core.Interfaces;


[ExcludeFromCodeCoverage]
internal class AuditableDataInterceptor(IHttpContextAccessor httpContextAccessor, TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        UpdateEntities(eventData.Context?.ChangeTracker);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        UpdateEntities(eventData.Context?.ChangeTracker);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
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

        foreach (var entity in changeTracker.Entries<IDeletable>().Where(ent => ent.State == EntityState.Modified).Select(entry => entry.Entity))
        {
            if (entity.IsDeleted)
            {
                entity.DeletedAt = timeProvider.GetUtcNow().UtcDateTime;
                entity.DeletedBy = GetUserId();
            }
        }
    }

    private string GetUserId() => httpContextAccessor.GetUserIdOrDefault();
}