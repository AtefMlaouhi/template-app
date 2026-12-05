using Egma.Technical.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Egma.Technical.Redis;

/// <summary>
/// Extension methods for registering Redis services.
/// </summary>
public static class RedisServiceCollectionExtensions
{
    /// <summary>
    /// Adds Redis connection and service to the dependency injection container.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="configuration">The configuration containing Redis settings</param>
    /// <param name="sectionName">The configuration section name (default: "Redis")</param>
    /// <returns>The service collection for chaining</returns>
    /// <exception cref="ArgumentNullException">Thrown if services or configuration is null</exception>
    /// <exception cref="InvalidOperationException">Thrown if Redis section not found or connection string missing</exception>
    public static IServiceCollection AddRedis(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "Redis")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);

        var section = configuration.GetSection(sectionName);
        if (!section.Exists())
            throw new InvalidOperationException($"Configuration section '{sectionName}' not found.");

        var options = section.Get<RedisConnectionOptions>()
            ?? throw new InvalidOperationException($"Failed to bind {sectionName} configuration to {nameof(RedisConnectionOptions)}.");

        if (string.IsNullOrWhiteSpace(options.ConnectionString))
            throw new InvalidOperationException($"{sectionName}:ConnectionString is required and cannot be empty.");

        return services.AddRedis(options);
    }

    /// <summary>
    /// Adds Redis connection and service to the dependency injection container using provided options.
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <param name="options">The Redis connection options</param>
    /// <returns>The service collection for chaining</returns>
    /// <exception cref="ArgumentNullException">Thrown if services or options is null</exception>
    /// <exception cref="ArgumentException">Thrown if connection string is empty</exception>
    public static IServiceCollection AddRedis(
        this IServiceCollection services,
        RedisConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ConnectionString);

        if (!options.Enabled)
            return services;

        services.AddSingleton(options);
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            // Add abortConnect=false to allow automatic reconnection if Redis is temporarily unavailable
            var connectionString = options.ConnectionString;
            if (!connectionString.Contains("abortConnect"))
            {
                connectionString += ",abortConnect=false";
            }
            
            return ConnectionMultiplexer.Connect(connectionString);
        });
        services.AddSingleton<IRedisService, RedisService>();

        // Register health check only if Redis is enabled
        services
            .AddHealthChecks()
            .AddCheck<RedisHealthCheck>(options.HealthCheckName, HealthStatus.Unhealthy);

        return services;
    }
}
