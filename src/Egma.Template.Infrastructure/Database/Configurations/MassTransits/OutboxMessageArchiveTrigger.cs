namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

internal static class OutboxMessageArchiveTrigger
{
    internal const string SourceTableName = "OutboxMessage";

    internal static string Name => $"TR_{SourceTableName}_Archive";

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
