namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

using Egma.Technical.Messaging;

internal sealed class MassTransitOutboxArchiveMonitor(MassTransitDbContext dbContext) : IOutboxArchiveMonitor
{
    public string Name => OutboxMessageArchiveTrigger.Name;

    public string UnavailableDescription
        => $"Trigger {Name} is missing or disabled: published messages are not archived.";

    public Task<bool> IsActiveAsync(CancellationToken cancellationToken)
        => OutboxMessageArchiveTrigger.IsActiveAsync(dbContext, cancellationToken);
}
