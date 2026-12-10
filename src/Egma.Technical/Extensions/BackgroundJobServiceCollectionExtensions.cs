using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Extensions.Logging;
using Egma.Technical.Correlation;
using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Egma.Technical.Observability;

namespace Egma.Technical.Extensions;

public static partial class BackgroundJobServiceCollectionExtensions
{
    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Memory cleanup job registered with cron schedule {Cron}")]
    private static partial void LogMemoryCleanupJobRegistered(ILogger logger, string cron);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Error during background jobs registration")]
    private static partial void LogJobRegistrationError(ILogger logger, Exception exception);


    public static WebApplicationBuilder AddBackgroundJobServices(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("Default");
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString, nameof(connectionString));

        // Hangfire configuration
        builder.Services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseFilter(new CorrelationJobFilter())
            .AddHangfireObservability()
            .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
            {
                SchemaName = "hangfire",
                PrepareSchemaIfNecessary = true,
                TryAutoDetectSchemaDependentOptions = false,
                CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                QueuePollInterval = TimeSpan.Zero,
                UseRecommendedIsolationLevel = true,
                DisableGlobalLocks = true
            }));

        // Register Hangfire server
        builder.Services.AddHangfireServer();

        // Register memory management services
        builder.Services.AddScoped<IMemoryManagementService, MemoryManagementService>();

        return builder;
    }


    public static WebApplication UseBackgroundJobSchedules(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
        var loggerFactory = app.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("BackgroundJobs");
        var cron = app.Configuration.GetRecurringJobCron("MemoryCleanup", Cron.MinuteInterval(1));

        try
        {
            recurringJobManager.AddOrUpdate<MemoryCleanupJob>(
                "memory-cleanup-job",
                job => job.ExecuteAsync(CancellationToken.None),
                cron,
                new RecurringJobOptions
                {
                    MisfireHandling = MisfireHandlingMode.Relaxed,
                    TimeZone = TimeZoneInfo.Local
                });

            LogMemoryCleanupJobRegistered(logger, cron);
        }
        catch (Exception ex)
        {
            LogJobRegistrationError(logger, ex);
            throw;
        }

        return app;
    }
}
