using Egma.Technical.Messaging;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Egma.Technical.Tests.Messaging;

public class OutboxArchiveHealthCheckTests
{
    [Theory]
    [InlineData(true, HealthStatus.Healthy)]
    [InlineData(false, HealthStatus.Unhealthy)]
    public async Task CheckHealthAsync_ReportsMonitorState(bool active, HealthStatus expected)
    {
        using var cancellation = new CancellationTokenSource();
        var monitor = Substitute.For<IOutboxArchiveMonitor>();
        monitor.IsActiveAsync(cancellation.Token).Returns(active);
        monitor.UnavailableDescription.Returns("Archive trigger is missing.");

        var result = await new OutboxArchiveHealthCheck(monitor)
            .CheckHealthAsync(new HealthCheckContext(), cancellation.Token);

        Assert.Equal(expected, result.Status);
        Assert.Equal(active ? null : monitor.UnavailableDescription, result.Description);
        Assert.Null(result.Exception);
        await monitor.Received(1).IsActiveAsync(cancellation.Token);
    }

    [Fact]
    public async Task CheckHealthAsync_PropagatesMonitorFailure()
    {
        var monitor = Substitute.For<IOutboxArchiveMonitor>();
        var exception = new InvalidOperationException("Database unavailable");
        monitor.IsActiveAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<bool>(exception));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OutboxArchiveHealthCheck(monitor).CheckHealthAsync(new HealthCheckContext()));

        Assert.Same(exception, actual);
    }

    [Fact]
    public async Task CheckHealthAsync_PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var monitor = Substitute.For<IOutboxArchiveMonitor>();
        monitor.IsActiveAsync(cancellation.Token).Returns(Task.FromCanceled<bool>(cancellation.Token));

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new OutboxArchiveHealthCheck(monitor)
                .CheckHealthAsync(new HealthCheckContext(), cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }
}
