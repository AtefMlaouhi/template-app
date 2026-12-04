using Egma.Technical.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Egma.Technical.Tests.Health;

public class RedisHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_ReturnsHealthyWhenRedisResponds()
    {
        var database = Substitute.For<IDatabase>();
        database.PingAsync().Returns(TimeSpan.FromMilliseconds(2));
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase().Returns(database);

        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Null(result.Description);
        Assert.Null(result.Exception);
        Assert.Empty(result.Data);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyWhenRedisFails()
    {
        var exception = new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Unavailable");
        var database = Substitute.For<IDatabase>();
        database.PingAsync().Returns(Task.FromException<TimeSpan>(exception));
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase().Returns(database);

        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("Redis is unavailable.", result.Description);
        Assert.Same(exception, result.Exception);
    }

    [Fact]
    public async Task CheckHealthAsync_PropagatesCancellationDuringPing()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var database = Substitute.For<IDatabase>();
        database.PingAsync().Returns(Task.FromException<TimeSpan>(new OperationCanceledException()));
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext(), cancellation.Token));
    }

    [Fact]
    public async Task CheckHealthAsync_CatchesOtherExceptionsAsUnhealthy()
    {
        var exception = new TimeoutException("Ping timeout");
        var database = Substitute.For<IDatabase>();
        database.PingAsync().Returns(Task.FromException<TimeSpan>(exception));
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase().Returns(database);

        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("Redis is unavailable.", result.Description);
        Assert.Same(exception, result.Exception);
    }
}
