using Egma.Template.Infrastructure.Jobs;
using Egma.Technical.Jobs;
using Egma.Technical.Messaging.Jobs;
using Hangfire;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Api.Extensions;

[ExcludeFromCodeCoverage]
internal static class RecurringJobsExtensions
{
    /// <summary>Recurring jobs of the application (registered once the Hangfire storage is configured).</summary>
    internal static void UseRecurringJobs(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
        var configuration = app.Services.GetRequiredService<IConfiguration>();

        // Clean up obsolete jobs that may cause type loading errors
        CleanupObsoleteJobs(recurringJobManager);

        recurringJobManager.AddOrUpdate<PurgeDeletedItemsJob>(
            PurgeDeletedItemsJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            Cron.Daily(2));

        recurringJobManager.AddOrUpdate<MemoryCleanupJob>(
            "memory-cleanup",
            job => job.ExecuteAsync(CancellationToken.None),
            Cron.MinuteInterval(10));

        // Schedule notification publishing job (observability testing)
        recurringJobManager.ScheduleNotificationPublishingJob(configuration);
    }

    /// <summary>Remove obsolete jobs that may no longer exist or have been renamed.</summary>
    private static void CleanupObsoleteJobs(IRecurringJobManager recurringJobManager)
    {
        // Jobs that were removed or renamed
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

