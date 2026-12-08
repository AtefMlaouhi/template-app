using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Extensions.Logging;
using Egma.Technical.Correlation;
using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Egma.Technical.Observability;

namespace Egma.Technical.Extensions;

/// <summary>
/// Extensions for registering and configuring background jobs.
/// </summary>
public static partial class BackgroundJobServiceCollectionExtensions
{
    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Memory cleanup job registered (every 10 minutes)")]
    private static partial void LogMemoryCleanupJobRegistered(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Error during background jobs registration")]
    private static partial void LogJobRegistrationError(ILogger logger, Exception exception);

    /// <summary>
    /// Registers background job services.
    /// </summary>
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

    /// <summary>
    /// Configures scheduled background jobs.
    /// </summary>
    public static WebApplication UseBackgroundJobSchedules(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
        var loggerFactory = app.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("BackgroundJobs");

        try
        {
            // 🔄 Memory cleanup job every 10 minutes
            recurringJobManager.AddOrUpdate<MemoryCleanupJob>(
                "memory-cleanup-job",
                job => job.ExecuteAsync(CancellationToken.None),
                Cron.MinuteInterval(1),
                new RecurringJobOptions
                {
                    MisfireHandling = MisfireHandlingMode.Relaxed,
                    TimeZone = TimeZoneInfo.Local
                });

            LogMemoryCleanupJobRegistered(logger);
        }
        catch (Exception ex)
        {
            LogJobRegistrationError(logger, ex);
            throw;
        }

        return app;
    }
}
