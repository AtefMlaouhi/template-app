using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Egma.Template.Infrastructure.Health;

[ExcludeFromCodeCoverage]
public class ReadinessCheck : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(HealthCheckResult.Healthy("A healthy result"));
    }
}