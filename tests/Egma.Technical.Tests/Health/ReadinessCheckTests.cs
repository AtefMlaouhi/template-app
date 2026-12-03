using Egma.Technical.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Egma.Technical.Tests.Health;

public class ReadinessCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_ReturnsHealthyResult()
    {
        var result = await new ReadinessCheck().CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal("A healthy result", result.Description);
    }
}
