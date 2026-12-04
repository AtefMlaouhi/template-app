using Egma.Technical.Redis;

namespace Egma.Technical.Tests.Redis;

public class RedisConnectionOptionsTests
{
    [Fact]
    public void Defaults_SetsEnabledTrue()
    {
        var options = new RedisConnectionOptions { ConnectionString = "localhost:6379" };
        Assert.True(options.Enabled);
    }

    [Fact]
    public void Defaults_SetsHealthCheckNameToRedis()
    {
        var options = new RedisConnectionOptions { ConnectionString = "localhost:6379" };
        Assert.Equal("redis", options.HealthCheckName);
    }

    [Fact]
    public void Defaults_SetsDefaultExpirationSeconds()
    {
        var options = new RedisConnectionOptions { ConnectionString = "localhost:6379" };
        Assert.Equal(3600, options.DefaultExpirationSeconds);
    }

    [Fact]
    public void ConnectionString_CanBeSet()
    {
        var options = new RedisConnectionOptions
        {
            ConnectionString = "redis.example.com:6379,password=secret"
        };
        Assert.Equal("redis.example.com:6379,password=secret", options.ConnectionString);
    }

    [Fact]
    public void Enabled_CanBeOverridden()
    {
        var options = new RedisConnectionOptions
        {
            ConnectionString = "localhost:6379",
            Enabled = false
        };
        Assert.False(options.Enabled);
    }

    [Fact]
    public void HealthCheckName_CanBeCustomized()
    {
        var options = new RedisConnectionOptions
        {
            ConnectionString = "localhost:6379",
            HealthCheckName = "cache-health"
        };
        Assert.Equal("cache-health", options.HealthCheckName);
    }

    [Fact]
    public void DefaultExpirationSeconds_CanBeCustomized()
    {
        var options = new RedisConnectionOptions
        {
            ConnectionString = "localhost:6379",
            DefaultExpirationSeconds = 7200
        };
        Assert.Equal(7200, options.DefaultExpirationSeconds);
    }

    [Fact]
    public void AllPropertiesCanBeSetTogether()
    {
        var options = new RedisConnectionOptions
        {
            ConnectionString = "redis-prod:6379",
            Enabled = true,
            HealthCheckName = "production-cache",
            DefaultExpirationSeconds = 1800
        };

        Assert.Equal("redis-prod:6379", options.ConnectionString);
        Assert.True(options.Enabled);
        Assert.Equal("production-cache", options.HealthCheckName);
        Assert.Equal(1800, options.DefaultExpirationSeconds);
    }
}
