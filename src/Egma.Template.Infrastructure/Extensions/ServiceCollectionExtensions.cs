using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Refit;
namespace Egma.Template.Infrastructure.Extensions;

using Technical.Abstractions.ExternalServices;
using Technical.Abstractions.Messaging.Publisher;
using Technical.Abstractions.Repositories;
using Technical.Abstractions.Tenants.Interfaces;
using Template.Application.Abstractions.Repositories;
using Template.Application.Abstractions.Tenants.Interfaces;
using Template.Application.Features.Outbox;
using Technical.Configurations;
using Technical.Correlation;
using Technical.Database.Interceptors;
using Technical.Messaging;
using Technical.Messaging.Jobs;
using Technical.Messaging.Notifications;
using Technical.Redis;
using Database;
using Database.Configurations.MassTransits;
using ExternalServices.ItemCatalog;
using ExternalServices.GitHub;
using Technical.Health;
using Jobs;
using Messaging.Consumers;
using Repositories;
using Messaging;
using Tenants;

[ExcludeFromCodeCoverage]
public static partial class ServiceCollectionExtensions
{
    private const string ConnectionStringName = "Default";

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure Service Bus connection string is not configured or contains placeholders. Azure Service Bus will not be available.")]
    private static partial void LogAzureServiceBusNotConfigured(ILogger logger);

    public static void AddInfrastructure(this WebApplicationBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        builder.Services.Configure<AppOptions>(configuration.GetSection(AppOptions.ConfigurationSectionKey));
        builder.Services.AddMessaging(configuration, builder.Environment);
        builder.Services.AddExternalServices(configuration);
        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
        builder.Services.AddRedis(configuration);
        builder.Services.AddHealthCheckService(configuration);
        builder.Services.AddPersistence(configuration);
        builder.Services.AddScoped<IItemRepository, ItemRepository>();
        builder.Services.AddScoped<ItemReadRepository>();
        builder.Services.AddScoped<IItemReadRepository>(provider => provider.GetRequiredService<ItemReadRepository>());
        if (configuration.GetValue<bool>("HybridCache:Items:Enabled"))
        {
            builder.Services.AddTechnicalHybridCache(configuration);
            builder.Services.Decorate<IItemReadRepository, CachedItemReadRepository>();
            builder.Services.Decorate<IUnityOfWork, ItemCacheInvalidatingUnitOfWork>();
        }
        builder.Services.AddScoped<PurgeDeletedItemsJob>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentTenantService, CurrentTenantService>();
        builder.Services.AddScoped<ITenantManagementService, TenantManagementService>();
    }

    public static void ApplyMigrations(this IServiceProvider services, bool isAuthorizedEnvironmentForDatabaseMigration)
    {
        if (!isAuthorizedEnvironmentForDatabaseMigration)
            return;

        using var scope = services.CreateScope();
        foreach (var context in new DbContext[]
                 {
                     scope.ServiceProvider.GetRequiredService<AppDbContext>(),
                     scope.ServiceProvider.GetRequiredService<MassTransitDbContext>()
                 })
        {
            if (context.Database.GetPendingMigrations().Any())
                context.Database.Migrate();
        }
    }

    private static void AddMessaging(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Add Azure Service Bus options (optional)
        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName))
            .ValidateDataAnnotations();

        services.AddHostedService<OutboxArchiveGuard>();

        // PRIMARY BUS: RabbitMQ (default IPublishEndpoint, IBus for internal communication)
        services.AddMassTransit(configurator =>
        {
            configurator.AddEntityFrameworkOutbox<MassTransitDbContext>(outbox =>
            {
                outbox.UseSqlServer();
                outbox.UseBusOutbox();
            });

            configurator.AddConsumer<ItemCreatedConsumer>();

            // Every consumer endpoint: limited retries, then inbox/outbox
            configurator.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1_000));
                endpoint.UseEntityFrameworkOutbox<MassTransitDbContext>(context);
            });
            configurator.ConfigureRabbitMqHealthCheck();

            configurator.UsingRabbitMq((context, bus) =>
            {
                var rabbitMq = context.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
                var logger = context.GetRequiredService<ILogger<IServiceCollection>>();
                bus.Host(rabbitMq.Host, rabbitMq.Port, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });
                bus.UseCorrelationFilters(context);
                if (configuration.GetValue<bool>("Messaging:ForceGcAfterConsume"))
                    bus.UseConsumeFilter(typeof(ConsumerMemoryCleanupFilter<>), context);
                bus.ConfigureEndpoints(context);
            });
        });

        // SECONDARY BUS: Azure Service Bus (IAzureBus for external communication)
        services.AddMassTransit<IAzureBus>(configurator =>
        {
            var connectionString = configuration[$"{AzureServiceBusOptions.SectionName}:ConnectionString"]?.Trim();
            var isConfigured = !string.IsNullOrEmpty(connectionString)
                && !connectionString.Contains("[your-namespace]")
                && !connectionString.Contains("[your-key]");

            if (isConfigured)
                configurator.ConfigureHealthCheckOptions(options => options.Name = "azure-service-bus");

            configurator.UsingAzureServiceBus((context, bus) =>
            {
                var logger = context.GetRequiredService<ILogger<IServiceCollection>>();

                if (!isConfigured)
                {
                    LogAzureServiceBusNotConfigured(logger);
                    return;
                }

                var options = context.GetRequiredService<IOptions<AzureServiceBusOptions>>().Value;
                var useEmulator = bus.ConfigureAzureServiceBusHost(options, environment);
                
                // Configure queue endpoint for Azure Service Bus
                bus.ReceiveEndpoint("queue.1", endpoint =>
                {
                    if (useEmulator)
                        endpoint.ConfigureEmulatorQueue();
                    endpoint.ConfigureConsumers(context);
                });
                
                bus.UseCorrelationFilters(context);
                bus.ConfigureEndpoints(context);
            });
        });

        services.AddScoped<IIntegrationEventPublisher, MassTransitMultiBusEventPublisher>();
        services.AddScoped<IOutboxArchiveStore, MassTransitOutboxArchiveStore>();
        services.AddSingleton<IOutboxReplayMessageRegistry, OutboxReplayMessageRegistry>();
        services.AddScoped<OutboxReplayService>();
        
        // Register notification publishing and consumer configuration
        services.AddNotificationPublishing();
        
        // Register factory to resolve notifications with proper bus endpoint resolution
        services.AddScoped<INotificationPublisher>(sp => NotificationPublisherFactory.Create(sp));
        
        // Register notification publishing job for Hangfire
        services.AddNotificationPublishingJob(configuration);
    }

    private static void AddExternalServices(this IServiceCollection services, IConfiguration configuration)
    {
        var useFake = configuration.GetValue<bool?>("UseFake")
            ?? throw new InvalidOperationException("Configuration 'UseFake' must be set explicitly (true or false).");

        services.AddGitHubService(configuration.GetSection("ExternalServices:GitHub"));

        if (useFake)
        {
            services.AddScoped<IItemCatalogService, FakeItemCatalogService>();
            return;
        }

        var baseUrl = configuration["ExternalServices:ItemCatalog:BaseUrl"];
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseAddress))
            throw new InvalidOperationException("Configuration 'ExternalServices:ItemCatalog:BaseUrl' must be an absolute URL when UseFake is false.");

        services.AddRefitClient<IItemCatalogApi>()
            .ConfigureHttpClient(client => client.BaseAddress = baseAddress);
        services.AddScoped<IItemCatalogService, ItemCatalogService>();
    }

    private static void AddHealthCheckService(this IServiceCollection services, IConfiguration configuration)
    {
        var healthChecks = services.AddHealthChecks()
            .AddCheck<ReadinessCheck>("Readiness", HealthStatus.Degraded)
            .AddCheck<OutboxArchiveHealthCheck>("outbox-archive", HealthStatus.Unhealthy);

        if (configuration.GetValue<bool?>("HealthChecks:Database:Enabled") ?? true)
            healthChecks.AddDatabaseHealthCheck<AppDbContext>("database");

        // Note: Redis health check is already registered by AddRedis() in AddInfrastructure
        // No need to register it again here
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        ArgumentException.ThrowIfNullOrEmpty(connectionString);

        services.AddScoped<PersistenceSaveChangesInterceptor>();
        services.AddScoped<IOutboxArchiveMonitor, MassTransitOutboxArchiveMonitor>();
        services.AddSingleton<DatabaseCommandPerformanceInterceptor>();
        services.AddScoped(_ => new Microsoft.Data.SqlClient.SqlConnection(connectionString));

        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseSqlServer(provider.GetRequiredService<Microsoft.Data.SqlClient.SqlConnection>(),
                sqlServer => sqlServer.EnableRetryOnFailure(maxRetryCount: 10, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null))
            .AddInterceptors(
                provider.GetRequiredService<PersistenceSaveChangesInterceptor>(),
                provider.GetRequiredService<DatabaseCommandPerformanceInterceptor>()));

        services.AddDbContext<MassTransitDbContext>((provider, options) => options
            .UseSqlServer(provider.GetRequiredService<Microsoft.Data.SqlClient.SqlConnection>(), sqlServer =>
            {
                sqlServer.EnableRetryOnFailure(maxRetryCount: 10, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null);
                sqlServer.MigrationsHistoryTable("__EFMigrationsHistory_MassTransit");
            }));

        services.AddScoped<IUnityOfWork>(provider => provider.GetRequiredService<AppDbContext>());
    }
}
