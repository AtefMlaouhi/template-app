using Egma.Template.Infrastructure.Jobs;
using Egma.Technical.Jobs;
using Hangfire;

namespace Egma.Template.Api.Extensions;

[ExcludeFromCodeCoverage]
internal static class RecurringJobsExtensions
{
    /// <summary>Recurring jobs of the application (registered once the Hangfire storage is configured).</summary>
    internal static void UseRecurringJobs(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();

        recurringJobManager.AddOrUpdate<PurgeDeletedItemsJob>(
            PurgeDeletedItemsJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            Cron.Daily(2));

        recurringJobManager.AddOrUpdate<MemoryCleanupJob>(
            "memory-cleanup",
            job => job.ExecuteAsync(CancellationToken.None),
            Cron.MinuteInterval(10));
    }
}
