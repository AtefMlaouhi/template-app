using Egma.Template.Infrastructure.Jobs;
using Egma.Technical.Jobs;
using Egma.Technical.Messaging.Jobs;
using Hangfire;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Api.Extensions;

[ExcludeFromCodeCoverage]
internal static class RecurringJobsExtensions
{
    internal static void UseRecurringJobs(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
        var configuration = app.Services.GetRequiredService<IConfiguration>();

        CleanupObsoleteJobs(recurringJobManager);

        var purgeCron = configuration.GetRecurringJobCron("PurgeDeletedItems", Cron.Daily(2));
        recurringJobManager.AddOrUpdate<PurgeDeletedItemsJob>(
            PurgeDeletedItemsJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            purgeCron);

        var memoryCleanupCron = configuration.GetRecurringJobCron("MemoryCleanup", Cron.MinuteInterval(10));
        recurringJobManager.AddOrUpdate<MemoryCleanupJob>(
            "memory-cleanup",
            job => job.ExecuteAsync(CancellationToken.None),
            memoryCleanupCron);

        recurringJobManager.ScheduleNotificationPublishingJob(configuration);
    }

    private static void CleanupObsoleteJobs(IRecurringJobManager recurringJobManager)
    {
        var obsoleteJobIds = new[]
        {
            "notification-demo-job",
            "notification-demo",
            "NotificationDemoJob"
        };

        foreach (var jobId in obsoleteJobIds)
        {
            try
            {
                recurringJobManager.RemoveIfExists(jobId);
            }
            catch (Exception ex)
            {
                // Log but don't fail - job may not exist
                System.Diagnostics.Debug.WriteLine($"Could not remove job '{jobId}': {ex.Message}");
            }
        }
    }
}

