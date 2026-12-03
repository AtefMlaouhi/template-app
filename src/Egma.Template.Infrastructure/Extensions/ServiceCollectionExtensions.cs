using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Refit;

namespace Egma.Template.Infrastructure.Extensions;

using Egma.Technical.Abstractions.ExternalServices;
using Egma.Technical.Abstractions.Messaging.Publisher;
using Egma.Technical.Abstractions.Repositories;
using Egma.Technical.Abstractions.Tenants.Interfaces;
using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Abstractions.Tenants.Interfaces;
using Application.Extensions.Options;
using Egma.Technical.Configurations;
using Egma.Technical.Correlation;
using Egma.Technical.Database.Interceptors;
using Database;
using Database.Interceptors;
using DateTimeProvider;
using Egma.Technical.Domain.Core.Interfaces;
using ExternalServices.ItemCatalog;
using Egma.Technical.Health;
using Jobs;
using Messaging;
using Messaging.Consumers;
using Repositories;
using Tenants;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    private const string ConnectionStringName = "Default";

    public static void AddInfrastructure(this WebApplicationBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        builder.Services.Configure<AppOptions>(configuration.GetSection(AppOptions.ConfigurationSectionKey));
        builder.Services.AddMessaging(configuration);
        builder.Services.AddExternalServices(configuration);
        builder.Services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        builder.Services.AddHealthCheckService();
        builder.Services.AddPersistence(configuration);
        builder.Services.AddScoped<IItemRepository, ItemRepository>();
        builder.Services.AddScoped<PurgeDeletedItemsJob>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentTenantService, CurrentTenantService>();
        builder.Services.AddScoped<ITenantManagementService, TenantManagementService>();
    }

    /// <summary>Applies pending migrations (business data and MassTransit) — only in authorized environments.</summary>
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

    private static void AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Before MassTransit: no message may be delivered while the outbox archive is not guaranteed.
        services.AddHostedService<OutboxArchiveGuard>();
        services.AddMassTransit(configurator =>
        {
            configurator.AddEntityFrameworkOutbox<MassTransitDbContext>(outbox =>
            {
                outbox.UseSqlServer();
                outbox.UseBusOutbox();
            });

            configurator.AddConsumer<ItemCreatedConsumer>();

            // Every consumer endpoint: limited retries, then inbox/outbox so that a redelivered message is processed once.
            configurator.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1_000));
                endpoint.UseEntityFrameworkOutbox<MassTransitDbContext>(context);
            });

            configurator.UsingRabbitMq((context, bus) =>
            {
                var rabbitMq = context.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
                bus.Host(rabbitMq.Host, rabbitMq.Port, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });
                bus.UseCorrelationFilters(context);
                bus.ConfigureEndpoints(context);
            });
        });
        services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();
        services.AddSingleton<IOutboxReplayMessageRegistry, OutboxReplayMessageRegistry>();
        services.AddScoped<OutboxReplayService>();
    }

    /// <summary>
    /// External dependencies: fake implementations when <c>UseFake = true</c>, real HTTP clients otherwise.
    /// <c>UseFake</c> must be set explicitly in every environment.
    /// </summary>
    private static void AddExternalServices(this IServiceCollection services, IConfiguration configuration)
    {
        var useFake = configuration.GetValue<bool?>("UseFake")
            ?? throw new InvalidOperationException("Configuration 'UseFake' must be set explicitly (true or false).");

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

    private static void AddHealthCheckService(this IServiceCollection services)
        => services.AddHealthChecks()
            .AddCheck<ReadinessCheck>("Readiness", HealthStatus.Degraded)
            .AddDbContextCheck<AppDbContext>("database", HealthStatus.Unhealthy)
            .AddCheck<OutboxArchiveHealthCheck>("outbox-archive", HealthStatus.Unhealthy);

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        ArgumentException.ThrowIfNullOrEmpty(connectionString);

        services.AddSingleton<AuditableDataInterceptor>();
        services.AddSingleton<DatabaseCommandPerformanceInterceptor>();
        services.AddScoped<DomainEventPublisherInterceptor>();
        // One connection per scope, shared by both contexts: business data and outbox are saved in one transaction.
        services.AddScoped(_ => new Microsoft.Data.SqlClient.SqlConnection(connectionString));

        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseSqlServer(provider.GetRequiredService<Microsoft.Data.SqlClient.SqlConnection>(),
                sqlServer => sqlServer.EnableRetryOnFailure(maxRetryCount: 10, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null))
            // Order matters: audit fields are set before domain events are dispatched.
            .AddInterceptors(
                provider.GetRequiredService<AuditableDataInterceptor>(),
                provider.GetRequiredService<DatabaseCommandPerformanceInterceptor>(),
                provider.GetRequiredService<DomainEventPublisherInterceptor>()));

        services.AddDbContext<MassTransitDbContext>((provider, options) => options
            .UseSqlServer(provider.GetRequiredService<Microsoft.Data.SqlClient.SqlConnection>(), sqlServer =>
            {
                sqlServer.EnableRetryOnFailure(maxRetryCount: 10, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null);
                sqlServer.MigrationsHistoryTable("__EFMigrationsHistory_MassTransit");
            }));

        services.AddScoped<IUnityOfWork>(provider => provider.GetRequiredService<AppDbContext>());
    }
}
