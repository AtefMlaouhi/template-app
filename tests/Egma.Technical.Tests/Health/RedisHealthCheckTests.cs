using Egma.Technical.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;
using System.Net;

namespace Egma.Technical.Tests.Health;

public class RedisHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_ReturnsHealthyWhenRedisResponds()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        server.PingAsync().Returns(TimeSpan.FromMilliseconds(2));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("responded", result.Description);
        Assert.Matches(@"responded in \d+[.,]00ms", result.Description); // Handle both . and ,
        Assert.Null(result.Exception);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyWhenServerIsNull()
    {
        // Arrange
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetEndPoints().Returns([]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns((IServer)null!);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("No Redis server endpoint found", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyWhenNotConnected()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(false);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("not connected", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyWhenPingReturnsZero()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        server.PingAsync().Returns(TimeSpan.Zero);
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("no response time", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyOnRedisConnectionException()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        var exception = new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Connection refused");
        server.PingAsync().Returns(Task.FromException<TimeSpan>(exception));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("connection failed", result.Description);
        Assert.Contains("Connection refused", result.Description);
        Assert.Equal(exception, result.Exception);
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyOnOperationTimeoutException()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        server.PingAsync().Returns(Task.FromException<TimeSpan>(new OperationCanceledException("Timeout")));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("timed out", result.Description);
        Assert.Contains("500ms", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_PropagatesApplicationCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        
        var server = Substitute.For<IServer>();
        server.PingAsync().Returns(Task.FromException<TimeSpan>(new OperationCanceledException("Cancelled")));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act & Assert - should rethrow when application cancels
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext(), cts.Token));
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsUnhealthyOnGenericException()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        var exception = new InvalidOperationException("Unexpected error");
        server.PingAsync().Returns(Task.FromException<TimeSpan>(exception));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Description);
        Assert.Contains("failed", result.Description);
        Assert.Contains("Unexpected error", result.Description);
        Assert.Equal(exception, result.Exception);
    }

    [Fact]
    public async Task CheckHealthAsync_IncludesTimingInHealthyResponse()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        const double expectedMs = 42.5;
        server.PingAsync().Returns(TimeSpan.FromMilliseconds(expectedMs));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.NotNull(result.Description);
        // Handle locale-specific decimal separator (. or ,)
        Assert.Matches(@"responded in 42[.,]50ms", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_CallsGetEndPointsToFindServer()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        server.PingAsync().Returns(TimeSpan.FromMilliseconds(1));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.IsConnected.Returns(true);
        var endpoints = new[] { new DnsEndPoint("localhost", 6382) };
        connection.GetEndPoints().Returns(endpoints);
        connection.GetServer(endpoints[0]).Returns(server);

        // Act
        await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        connection.Received(1).GetEndPoints();
        connection.Received(1).GetServer(Arg.Any<EndPoint>());
    }

    [Fact]
    public async Task CheckHealthAsync_ChecksConnectionStatusBeforePing()
    {
        // Arrange
        var server = Substitute.For<IServer>();
        server.PingAsync().Returns(TimeSpan.FromMilliseconds(1));
        
        var connection = Substitute.For<IConnectionMultiplexer>();
        // IsConnected is false, so PingAsync should never be called
        connection.IsConnected.Returns(false);
        connection.GetEndPoints().Returns([new DnsEndPoint("localhost", 6382)]);
        connection.GetServer(Arg.Any<EndPoint>()).Returns(server);

        // Act
        var result = await new RedisHealthCheck(connection).CheckHealthAsync(new HealthCheckContext());

        // Assert
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        // Verify PingAsync was never called because connection check failed first
        await server.DidNotReceive().PingAsync();
    }
}
