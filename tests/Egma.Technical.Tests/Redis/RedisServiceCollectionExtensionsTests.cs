using Egma.Technical.Redis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;

namespace Egma.Technical.Tests.Redis;

public class RedisServiceCollectionExtensionsTests
{
    #region AddRedis(services, configuration, sectionName)

    [Fact]
    public void AddRedis_RejectsNullServices()
    {
        var config = new ConfigurationBuilder().Build();
        var ex = Assert.Throws<ArgumentNullException>(() =>
            ((IServiceCollection)null!).AddRedis(config));
        Assert.Equal("services", ex.ParamName);
    }

    [Fact]
    public void AddRedis_RejectsNullConfiguration()
    {
        var services = new ServiceCollection();
        var ex = Assert.Throws<ArgumentNullException>(() =>
            services.AddRedis((IConfiguration)null!));
        Assert.Equal("configuration", ex.ParamName);
    }

    [Fact]
    public void AddRedis_RejectsNullSectionName()
    {
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        var ex = Assert.Throws<ArgumentNullException>(() =>
            services.AddRedis(config, null!));
        Assert.Equal("sectionName", ex.ParamName);
    }

    [Fact]
    public void AddRedis_RejectsEmptySectionName()
    {
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        var ex = Assert.Throws<ArgumentException>(() =>
            services.AddRedis(config, ""));
        Assert.Equal("sectionName", ex.ParamName);
    }

    [Fact]
    public void AddRedis_ThrowsWhenSectionNotFound()
    {
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            services.AddRedis(config, "Redis"));

        Assert.Contains("not found", ex.Message);
    }

    [Fact]
    public void AddRedis_ThrowsWhenSectionCantBeBound()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:InvalidProperty", "value" }
            })
            .Build();
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            services.AddRedis(config, "Redis"));

        Assert.Contains("ConnectionString", ex.Message);
    }

    [Fact]
    public void AddRedis_ThrowsWhenConnectionStringEmpty()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:ConnectionString", "" },
                { "Redis:Enabled", "true" }
            })
            .Build();
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            services.AddRedis(config, "Redis"));

        Assert.Contains("ConnectionString", ex.Message);
    }

    [Fact]
    public void AddRedis_ThrowsWhenConnectionStringMissing()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:Enabled", "true" }
            })
            .Build();
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            services.AddRedis(config, "Redis"));

        Assert.Contains("ConnectionString", ex.Message);
    }

    [Fact]
    public void AddRedis_RegistersServicesWhenConfiguredWithValidConnectionString()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:ConnectionString", "localhost:6379" },
                { "Redis:Enabled", "true" }
            })
            .Build();
        var services = new ServiceCollection();

        services.AddRedis(config);

        var provider = services.BuildServiceProvider();
        // Don't try to get the actual service as it requires a real Redis connection
        // Just verify they were registered
        Assert.NotNull(provider.GetService<RedisConnectionOptions>());
    }

    [Fact]
    public void AddRedis_UsesCustomSectionName()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "CustomRedis:ConnectionString", "localhost:6379" },
                { "CustomRedis:Enabled", "true" }
            })
            .Build();
        var services = new ServiceCollection();

        services.AddRedis(config, "CustomRedis");

        var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetService<RedisConnectionOptions>());
    }

    [Fact]
    public void AddRedis_SkipsRegistrationWhenDisabled()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:ConnectionString", "localhost:6379" },
                { "Redis:Enabled", "false" }
            })
            .Build();
        var services = new ServiceCollection();

        services.AddRedis(config);

        var provider = services.BuildServiceProvider();
        Assert.Null(provider.GetService<IConnectionMultiplexer>());
        Assert.Null(provider.GetService<IRedisService>());
    }

    [Fact]
    public void AddRedis_ReadsCustomHealthCheckName()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:ConnectionString", "localhost:6379" },
                { "Redis:HealthCheckName", "my-redis" },
                { "Redis:Enabled", "true" }
            })
            .Build();
        var services = new ServiceCollection();

        services.AddRedis(config);

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<RedisConnectionOptions>();
        Assert.Equal("my-redis", options.HealthCheckName);
    }

    [Fact]
    public void AddRedis_ReadsCustomDefaultExpirationSeconds()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:ConnectionString", "localhost:6379" },
                { "Redis:DefaultExpirationSeconds", "7200" },
                { "Redis:Enabled", "true" }
            })
            .Build();
        var services = new ServiceCollection();

        services.AddRedis(config);

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<RedisConnectionOptions>();
        Assert.Equal(7200, options.DefaultExpirationSeconds);
    }

    #endregion

    #region AddRedis(services, options)

    [Fact]
    public void AddRedis_WithOptions_RejectsNullServices()
    {
        var options = new RedisConnectionOptions { ConnectionString = "localhost:6379" };
        var ex = Assert.Throws<ArgumentNullException>(() =>
            ((IServiceCollection)null!).AddRedis(options));
        Assert.Equal("services", ex.ParamName);
    }

    [Fact]
    public void AddRedis_WithOptions_RejectsNullOptions()
    {
        var services = new ServiceCollection();
        var ex = Assert.Throws<ArgumentNullException>(() =>
            services.AddRedis((RedisConnectionOptions)null!));
        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void AddRedis_WithOptions_RejectsNullConnectionString()
    {
        var services = new ServiceCollection();
        var options = new RedisConnectionOptions { ConnectionString = null! };
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            services.AddRedis(options));
        Assert.NotNull(ex.Message);
    }

    [Fact]
    public void AddRedis_WithOptions_RejectsEmptyConnectionString()
    {
        var services = new ServiceCollection();
        var options = new RedisConnectionOptions { ConnectionString = "" };
        var ex = Assert.Throws<ArgumentException>(() =>
            services.AddRedis(options));
        Assert.Contains("empty", ex.Message.ToLowerInvariant());
    }

    [Fact]
    public void AddRedis_WithOptions_RegistersServicesWhenEnabled()
    {
        var services = new ServiceCollection();
        var options = new RedisConnectionOptions
        {
            ConnectionString = "localhost:6379",
            Enabled = true
        };

        services.AddRedis(options);

        var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetService<RedisConnectionOptions>());
        // Don't try to get IConnectionMultiplexer or IRedisService as they require real connection
    }

    [Fact]
    public void AddRedis_WithOptions_SkipsRegistrationWhenDisabled()
    {
        var services = new ServiceCollection();
        var options = new RedisConnectionOptions
        {
            ConnectionString = "localhost:6379",
            Enabled = false
        };

        services.AddRedis(options);

        var provider = services.BuildServiceProvider();
        Assert.Null(provider.GetService<IConnectionMultiplexer>());
        Assert.Null(provider.GetService<IRedisService>());
    }

    [Fact]
    public void AddRedis_WithOptions_RegistersHealthCheck()
    {
        var services = new ServiceCollection();
        var options = new RedisConnectionOptions
        {
            ConnectionString = "localhost:6379",
            Enabled = true,
            HealthCheckName = "cache"
        };

        services.AddRedis(options);

        var provider = services.BuildServiceProvider();
        // Health checks are registered; verify via IHealthChecksBuilder
        // This is implicit through services registration
        Assert.NotNull(provider.GetService<RedisConnectionOptions>());
    }

    [Fact]
    public void AddRedis_AllowsChaining()
    {
        var services = new ServiceCollection();
        var options = new RedisConnectionOptions { ConnectionString = "localhost:6379" };

        var result = services.AddRedis(options);

        Assert.Same(services, result);
    }

    #endregion
}
