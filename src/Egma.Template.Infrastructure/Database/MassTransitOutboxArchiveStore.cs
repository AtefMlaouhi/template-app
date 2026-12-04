namespace Egma.Template.Infrastructure.Database;

using Egma.Technical.Messaging;

internal sealed class MassTransitOutboxArchiveStore(MassTransitDbContext dbContext) : IOutboxArchiveStore
{
    public Task<OutboxMessageArchive?> FindAsync(long archiveId, CancellationToken cancellationToken)
        => dbContext.OutboxMessageArchives
            .FirstOrDefaultAsync(message => message.ArchiveId == archiveId, cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await dbContext.CommitAsync(cancellationToken).Switch(
            _ => { },
            _ => throw new InvalidOperationException("Unable to persist the replay and its outbox message."));
    }
}
