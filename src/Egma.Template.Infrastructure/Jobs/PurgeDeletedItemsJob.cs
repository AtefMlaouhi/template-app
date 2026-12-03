using Microsoft.Extensions.Logging;

namespace Egma.Template.Infrastructure.Jobs;

using Egma.Template.Application.Abstractions.Repositories;
using Egma.Technical.Domain.Core.Interfaces;

/// <summary>Example recurring Hangfire job: physically deletes the items soft-deleted more than 30 days ago.</summary>
public sealed partial class PurgeDeletedItemsJob(
    IItemRepository itemRepository,
    TimeProvider timeProvider,
    ILogger<PurgeDeletedItemsJob> logger)
{
    public const string JobId = "purge-deleted-items";
    internal static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(30);

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var purged = await itemRepository.PurgeDeletedAsync(timeProvider.GetUtcNow().UtcDateTime - RetentionPeriod, cancellationToken);
        LogPurged(logger, purged);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} deleted item(s) purged")]
    private static partial void LogPurged(ILogger logger, int count);
}
