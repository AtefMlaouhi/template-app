using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Egma.Technical.Messaging.Jobs;

/// <summary>
/// Extension methods for registering and scheduling the notification publishing job.
/// </summary>
public static class NotificationPublishingJobExtensions
{
    private const string JobId = "notification-publishing-job";

    /// <summary>
    /// Adds the NotificationPublishingJob to the dependency injection container.
    /// </summary>
    public static IServiceCollection AddNotificationPublishingJob(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<NotificationPublishingJob>();
        return services;
    }

    /// <summary>
    /// Schedules the notification publishing job to run every 10 minutes.
    /// Call this during application startup via RecurringJobsExtensions.
    /// </summary>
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

        recurringJobManager.AddOrUpdate<NotificationPublishingJob>(
            JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            Cron.MinuteInterval(10),
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc }
        );
    }
}
