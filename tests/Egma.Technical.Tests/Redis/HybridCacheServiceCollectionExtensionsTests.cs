using Egma.Technical.Redis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Egma.Technical.Tests.Redis;

public sealed class HybridCacheServiceCollectionExtensionsTests
{
    [Fact]
    public async Task AddTechnicalHybridCache_CachesAndInvalidatesTaggedEntries()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTechnicalHybridCache(Configuration());
        using var provider = services.BuildServiceProvider();
        var cache = provider.GetRequiredService<HybridCache>();
        var calls = 0;

        async ValueTask<string> CreateValue(CancellationToken token)
        {
            Interlocked.Increment(ref calls);
            await Task.Delay(50, token);
            return "value";
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => cache.GetOrCreateAsync("item", CreateValue, tags: ["items"]).AsTask()));
        Assert.All(results, result => Assert.Equal("value", result));
        Assert.Equal(1, calls);

        await cache.RemoveByTagAsync("items");
        Assert.Equal("value", await cache.GetOrCreateAsync("item", CreateValue, tags: ["items"]));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task AddTechnicalHybridCache_UsesAnExistingDistributedCache()
    {
        var sharedServices = new ServiceCollection();
        sharedServices.AddDistributedMemoryCache();
        using var sharedProvider = sharedServices.BuildServiceProvider();
        IDistributedCache sharedCache = new SharedDistributedCache(
            sharedProvider.GetRequiredService<IDistributedCache>());

        ServiceProvider CreateProvider()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(sharedCache);
            services.AddTechnicalHybridCache(Configuration());
            return services.BuildServiceProvider();
        }

        using var first = CreateProvider();
        using var second = CreateProvider();
        await first.GetRequiredService<HybridCache>().SetAsync("shared", "cached");
        var calls = 0;
        var result = await second.GetRequiredService<HybridCache>().GetOrCreateAsync(
            "shared", _ =>
            {
                calls++;
                return ValueTask.FromResult("new");
            });

        Assert.Equal("cached", result);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void AddTechnicalHybridCache_AppliesConfigurationAndRegistersRedis()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTechnicalHybridCache(Configuration(new()
        {
            ["HybridCache:UseRedis"] = "true",
            ["HybridCache:RedisInstanceName"] = "sample:",
            ["HybridCache:MaximumKeyLength"] = "128",
            ["HybridCache:MaximumPayloadBytes"] = "2048",
            ["HybridCache:Expiration"] = "00:20:00",
            ["HybridCache:LocalCacheExpiration"] = "00:02:00",
            ["Redis:ConnectionString"] = "localhost:6379"
        }));
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<HybridCacheOptions>>().Value;
        var redis = provider.GetRequiredService<IOptions<RedisCacheOptions>>().Value;

        Assert.Equal(128, options.MaximumKeyLength);
        Assert.Equal(2048, options.MaximumPayloadBytes);
        Assert.Equal(TimeSpan.FromMinutes(20), options.DefaultEntryOptions!.Expiration);
        Assert.Equal(TimeSpan.FromMinutes(2), options.DefaultEntryOptions.LocalCacheExpiration);
        Assert.Equal("localhost:6379", redis.Configuration);
        Assert.Equal("sample:", redis.InstanceName);
        Assert.IsAssignableFrom<RedisCache>(provider.GetRequiredService<IDistributedCache>());
    }

    [Theory]
    [InlineData("HybridCache:MaximumKeyLength", "0")]
    [InlineData("HybridCache:MaximumPayloadBytes", "-1")]
    [InlineData("HybridCache:Expiration", "00:00:00")]
    [InlineData("HybridCache:LocalCacheExpiration", "-00:00:01")]
    public void AddTechnicalHybridCache_RejectsInvalidLimits(string key, string value)
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddTechnicalHybridCache(Configuration(new() { [key] = value })));
        Assert.Empty(services);
    }

    [Fact]
    public void AddTechnicalHybridCache_RejectsMissingRedisConnection()
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddTechnicalHybridCache(Configuration(new() { ["HybridCache:UseRedis"] = "true" })));
        Assert.Empty(services);
    }

    [Fact]
    public void AddTechnicalHybridCache_DoesNotOverrideExistingDistributedCache()
    {
        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();

        Assert.Throws<InvalidOperationException>(() => services.AddTechnicalHybridCache(Configuration(new()
        {
            ["HybridCache:UseRedis"] = "true",
            ["Redis:ConnectionString"] = "localhost:6379"
        })));
    }

    private static IConfiguration Configuration(Dictionary<string, string?>? values = null)
        => new ConfigurationBuilder().AddInMemoryCollection(values ?? []).Build();

    private sealed class SharedDistributedCache(IDistributedCache inner) : IDistributedCache
    {
        public byte[]? Get(string key) => inner.Get(key);
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => inner.GetAsync(key, token);
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => inner.Set(key, value, options);
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
            => inner.SetAsync(key, value, options, token);
        public void Refresh(string key) => inner.Refresh(key);
        public Task RefreshAsync(string key, CancellationToken token = default) => inner.RefreshAsync(key, token);
        public void Remove(string key) => inner.Remove(key);
        public Task RemoveAsync(string key, CancellationToken token = default) => inner.RemoveAsync(key, token);
    }
}
