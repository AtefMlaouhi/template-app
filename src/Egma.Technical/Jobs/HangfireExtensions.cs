using Hangfire;
using Hangfire.SqlServer;
using Egma.Technical.Correlation;
using Egma.Technical.Jobs.MemoryManagement;

namespace Egma.Technical.Jobs;

public static class HangfireExtensions
{
    public static void AddBackgroundJobs(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("Default");
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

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

        builder.Services.AddHangfireServer();
        
        // Add memory management service
        builder.Services.AddSingleton<IMemoryManagementService, MemoryManagementService>();
    }
}