namespace Egma.Technical.Jobs;

public static class HangfireRecurringJobConfigurationExtensions
{
    public static string GetRecurringJobCron(
        this IConfiguration configuration,
        string jobName,
        string defaultCron)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(jobName);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultCron);

        var configurationPath = $"Hangfire:RecurringJobs:{jobName}:Cron";
        var cron = configuration[configurationPath];
        if (cron is null)
            return defaultCron;
        if (string.IsNullOrWhiteSpace(cron))
            throw new InvalidOperationException($"Configuration '{configurationPath}' must not be empty.");

        return cron;
    }
}
