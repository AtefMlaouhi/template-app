using Hangfire;
using Egma.Technical.Jobs;

namespace Egma.Technical.Messaging.Jobs;

public static class NotificationPublishingJobExtensions
{
    private const string JobId = "notification-publishing-job";

    public static IServiceCollection AddNotificationPublishingJob(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<NotificationPublishingJob>();
        return services;
    }

    public static void ScheduleNotificationPublishingJob(this IRecurringJobManager recurringJobManager, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(recurringJobManager);
        ArgumentNullException.ThrowIfNull(configuration);

        var enablePublishing = configuration.GetValue<bool>("Messaging:EnableNotificationPublishing");
        
        if (!enablePublishing)
        {
            recurringJobManager.RemoveIfExists(JobId);
            return;
        }

        var cron = configuration.GetRecurringJobCron("NotificationPublishing", Cron.MinuteInterval(10));
        recurringJobManager.AddOrUpdate<NotificationPublishingJob>(
            JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            cron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc }
        );
    }
}
