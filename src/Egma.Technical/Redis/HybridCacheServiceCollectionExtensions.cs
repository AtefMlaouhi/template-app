using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;

namespace Egma.Technical.Redis;

public static class HybridCacheServiceCollectionExtensions
{
    public static IHybridCacheBuilder AddTechnicalHybridCache(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection("HybridCache");
        var maximumKeyLength = section.GetValue<int?>("MaximumKeyLength");
        var maximumPayloadBytes = section.GetValue<long?>("MaximumPayloadBytes");
        var expiration = section.GetValue<TimeSpan?>("Expiration");
        var localExpiration = section.GetValue<TimeSpan?>("LocalCacheExpiration");

        if (maximumKeyLength is <= 0 || maximumPayloadBytes is <= 0
            || expiration <= TimeSpan.Zero || localExpiration <= TimeSpan.Zero)
            throw new InvalidOperationException("HybridCache limits and expiration values must be positive.");

        ConfigureRedis(services, configuration, section);

        return services.AddHybridCache(options =>
        {
            options.MaximumKeyLength = maximumKeyLength ?? options.MaximumKeyLength;
            options.MaximumPayloadBytes = maximumPayloadBytes ?? options.MaximumPayloadBytes;
            if (expiration is not null || localExpiration is not null)
                options.DefaultEntryOptions = new HybridCacheEntryOptions
                {
                    Expiration = expiration,
                    LocalCacheExpiration = localExpiration
                };
        });
    }

    private static void ConfigureRedis(
        IServiceCollection services,
        IConfiguration configuration,
        IConfigurationSection section)
    {
        if (!section.GetValue<bool>("UseRedis"))
            return;

        var connectionString = configuration["Redis:ConnectionString"];
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Configuration 'Redis:ConnectionString' is required when 'HybridCache:UseRedis' is true.");
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IDistributedCache)))
            throw new InvalidOperationException("An IDistributedCache is already registered; disable 'HybridCache:UseRedis' to use it.");

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = connectionString;
            options.InstanceName = section["RedisInstanceName"];
        });
    }
}
