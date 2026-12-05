using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace Egma.Technical.Health;

public sealed class RedisHealthCheck(IConnectionMultiplexer connectionMultiplexer) : IHealthCheck
{
    private const int PingTimeoutMs = 500; // Fast timeout - 500ms

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var server = connectionMultiplexer.GetServer(connectionMultiplexer.GetEndPoints().FirstOrDefault());
            if (server == null)
                return HealthCheckResult.Unhealthy("No Redis server endpoint found.");

            if (!connectionMultiplexer.IsConnected)
                return HealthCheckResult.Unhealthy("Redis multiplexer not connected.");

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(PingTimeoutMs);

            var pong = await server.PingAsync();
            
            return pong == TimeSpan.Zero
                ? HealthCheckResult.Unhealthy("Redis ping returned no response time.")
                : HealthCheckResult.Healthy($"Redis responded in {pong.TotalMilliseconds:F2}ms.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy($"Redis health check timed out after {PingTimeoutMs}ms.");
        }
        catch (RedisConnectionException exception)
        {
            return HealthCheckResult.Unhealthy($"Redis connection failed: {exception.Message}", exception);
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy($"Redis health check failed: {exception.Message}", exception);
        }
    }
}
