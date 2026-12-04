namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

/// <summary>
/// Trigger copying every message written to the MassTransit outbox into <see cref="Egma.Technical.Messaging.OutboxMessageArchive"/>,
/// in the same transaction. It is created by the <c>add-outbox-message-archive-trigger</c> migration.
/// </summary>
internal static class OutboxMessageArchiveTrigger
{
    internal const string SourceTableName = "OutboxMessage";

    internal static string Name => $"TR_{SourceTableName}_Archive";

    /// <summary>True when the trigger exists and is enabled on the outbox table of <paramref name="context"/>.</summary>
    internal static async Task<bool> IsActiveAsync(MassTransitDbContext context, CancellationToken cancellationToken)
    {
        var outboxTable = $"[{context.Model.GetDefaultSchema() ?? "dbo"}].[{SourceTableName}]";
        var activeTriggers = await context.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM sys.triggers
                WHERE name = {Name} AND is_disabled = 0 AND parent_id = OBJECT_ID({outboxTable})
                """)
            .SingleAsync(cancellationToken);
        return activeTriggers == 1;
    }
}
