using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Egma.Template.Infrastructure.Messaging;

using Database;
using Database.Configurations.MassTransits;

/// <summary>
/// Every message published on RabbitMQ must be archived. Archiving is done by a trigger on the outbox table:
/// the application refuses to start without it (registered before MassTransit, so nothing is delivered first).
/// </summary>
internal sealed partial class OutboxArchiveGuard(IServiceScopeFactory scopeFactory, ILogger<OutboxArchiveGuard> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MassTransitDbContext>();
        if (await OutboxMessageArchiveTrigger.IsActiveAsync(context, cancellationToken))
        {
            return;
        }

        LogTriggerMissing(logger, OutboxMessageArchiveTrigger.Name);
        throw new InvalidOperationException(
            $"Trigger {OutboxMessageArchiveTrigger.Name} is missing or disabled: published messages would not be archived. " +
            "Apply the MassTransitDbContext migrations before starting the application.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Critical, Message = "Outbox archive trigger {Trigger} is missing or disabled: startup aborted.")]
    private static partial void LogTriggerMissing(ILogger logger, string trigger);
}

/// <summary>Reports the application as unhealthy if the outbox archive trigger disappears or is disabled at runtime.</summary>
internal sealed class OutboxArchiveHealthCheck(MassTransitDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext healthCheckContext, CancellationToken cancellationToken = default)
        => await OutboxMessageArchiveTrigger.IsActiveAsync(dbContext, cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"Trigger {OutboxMessageArchiveTrigger.Name} is missing or disabled: published messages are not archived.");
}
