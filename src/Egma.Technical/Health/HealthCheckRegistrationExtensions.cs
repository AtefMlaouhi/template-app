using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Egma.Technical.Health;

public static class HealthCheckRegistrationExtensions
{
    public static IHealthChecksBuilder AddDatabaseHealthCheck<TContext>(
        this IHealthChecksBuilder builder,
        string name,
        HealthStatus failureStatus = HealthStatus.Unhealthy)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return builder.AddCheck<DatabaseHealthCheck<TContext>>(name, failureStatus);
    }

    public static IServiceCollection AddRedisHealthCheck(
        this IServiceCollection services,
        string connectionString,
        string name = "redis",
        HealthStatus failureStatus = HealthStatus.Unhealthy)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(connectionString));
        services.AddHealthChecks().AddCheck<RedisHealthCheck>(name, failureStatus);
        return services;
    }

    public static void ConfigureRabbitMqHealthCheck(this IBusRegistrationConfigurator configurator)
    {
        ArgumentNullException.ThrowIfNull(configurator);
        configurator.ConfigureHealthCheckOptions(options => options.Name = "rabbitmq");
    }
}
