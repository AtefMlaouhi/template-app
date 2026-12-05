using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Extensions.Logging;
using Egma.Technical.Correlation;
using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;

namespace Egma.Technical.Extensions;

/// <summary>
/// Extensions pour l'enregistrement et la configuration des jobs de fond.
/// </summary>
public static partial class BackgroundJobServiceCollectionExtensions
{
    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Job de nettoyage mémoire enregistré (toutes les 10 minutes)")]
    private static partial void LogMemoryCleanupJobRegistered(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Erreur lors de l'enregistrement des jobs planifiés")]
    private static partial void LogJobRegistrationError(ILogger logger, Exception exception);
    /// <summary>
    /// Enregistre les services de jobs de fond.
    /// </summary>
    public static WebApplicationBuilder AddBackgroundJobServices(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("Default");
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString, nameof(connectionString));

        // Configuration Hangfire
        builder.Services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseFilter(new CorrelationJobFilter())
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

        // Enregistrer le serveur Hangfire
        builder.Services.AddHangfireServer();

        // Enregistrer les services de gestion de mémoire
        builder.Services.AddScoped<IMemoryManagementService, MemoryManagementService>();

        return builder;
    }

    /// <summary>
    /// Configure les jobs planifiés.
    /// </summary>
    public static WebApplication UseBackgroundJobSchedules(this WebApplication app)
    {
        var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();
        var loggerFactory = app.Services.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("BackgroundJobs");

        try
        {
            // 🔄 Job de nettoyage mémoire toutes les 10 minutes
            recurringJobManager.AddOrUpdate<MemoryCleanupJob>(
                "memory-cleanup-job",
                job => job.ExecuteAsync(CancellationToken.None),
                Cron.MinuteInterval(10),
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
