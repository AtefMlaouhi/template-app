using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Messaging;

public interface IOutboxArchiveMonitor
{
    string Name { get; }
    string UnavailableDescription { get; }
    Task<bool> IsActiveAsync(CancellationToken cancellationToken);
}

public sealed partial class OutboxArchiveGuard(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxArchiveGuard> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var monitor = scope.ServiceProvider.GetRequiredService<IOutboxArchiveMonitor>();
        if (await monitor.IsActiveAsync(cancellationToken))
        {
            return;
        }

        LogMonitorInactive(logger, monitor.Name);
        throw new InvalidOperationException(
            $"{monitor.UnavailableDescription} Apply the required database migrations before starting the application.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Critical, Message = "Outbox archive monitor {Name} is inactive: startup aborted.")]
    private static partial void LogMonitorInactive(ILogger logger, string name);
}

public sealed class OutboxArchiveHealthCheck(IOutboxArchiveMonitor monitor) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext healthCheckContext,
        CancellationToken cancellationToken = default)
        => await monitor.IsActiveAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy(monitor.UnavailableDescription);
}
