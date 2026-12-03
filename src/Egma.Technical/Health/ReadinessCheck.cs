using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Egma.Technical.Health;

public class ReadinessCheck : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(HealthCheckResult.Healthy("A healthy result"));
    }
}