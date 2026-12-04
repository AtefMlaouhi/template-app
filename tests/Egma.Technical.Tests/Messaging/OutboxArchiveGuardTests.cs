using Egma.Technical.Messaging;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Tests.Messaging;

public class OutboxArchiveGuardTests
{
    private readonly IServiceScopeFactory scopeFactory = Substitute.For<IServiceScopeFactory>();
    private readonly IServiceScope scope = Substitute.For<IServiceScope, IAsyncDisposable>();
    private readonly IServiceProvider serviceProvider = Substitute.For<IServiceProvider>();
    private readonly IOutboxArchiveMonitor monitor = Substitute.For<IOutboxArchiveMonitor>();
    private readonly ILogger<OutboxArchiveGuard> logger = Substitute.For<ILogger<OutboxArchiveGuard>>();

    public OutboxArchiveGuardTests()
    {
        scopeFactory.CreateScope().Returns(scope);
        scope.ServiceProvider.Returns(serviceProvider);
        serviceProvider.GetService(typeof(IOutboxArchiveMonitor)).Returns(monitor);
        monitor.Name.Returns("Outbox archive trigger");
        monitor.UnavailableDescription.Returns("The archive trigger is missing.");
        logger.IsEnabled(LogLevel.Critical).Returns(true);
    }

    [Fact]
    public async Task StartAsync_AllowsActiveMonitorAndDisposesScopeAsynchronously()
    {
        using var cancellation = new CancellationTokenSource();
        monitor.IsActiveAsync(cancellation.Token).Returns(true);

        await new OutboxArchiveGuard(scopeFactory, logger).StartAsync(cancellation.Token);

        await monitor.Received(1).IsActiveAsync(cancellation.Token);
        await ((IAsyncDisposable)scope).Received(1).DisposeAsync();
        scope.DidNotReceive().Dispose();
        Assert.DoesNotContain(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
    }

    [Fact]
    public async Task StartAsync_LogsCriticalAndRejectsInactiveMonitor()
    {
        monitor.IsActiveAsync(Arg.Any<CancellationToken>()).Returns(false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OutboxArchiveGuard(scopeFactory, logger).StartAsync(CancellationToken.None));

        Assert.Equal(
            "The archive trigger is missing. Apply the required database migrations before starting the application.",
            exception.Message);
        var log = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
        Assert.Equal(LogLevel.Critical, log.GetArguments()[0]);
        var state = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(log.GetArguments()[2]);
        Assert.Contains(state, value => value.Key == "Name" && Equals(value.Value, monitor.Name));
        await ((IAsyncDisposable)scope).Received(1).DisposeAsync();
    }

    [Fact]
    public async Task StartAsync_PropagatesMonitorFailureAndDisposesScope()
    {
        var exception = new InvalidOperationException("Database unavailable");
        monitor.IsActiveAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<bool>(exception));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OutboxArchiveGuard(scopeFactory, logger).StartAsync(CancellationToken.None));

        Assert.Same(exception, actual);
        await ((IAsyncDisposable)scope).Received(1).DisposeAsync();
        Assert.DoesNotContain(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
    }

    [Fact]
    public async Task StartAsync_PropagatesCancellationAndDisposesScope()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        monitor.IsActiveAsync(cancellation.Token).Returns(Task.FromCanceled<bool>(cancellation.Token));

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new OutboxArchiveGuard(scopeFactory, logger).StartAsync(cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        await ((IAsyncDisposable)scope).Received(1).DisposeAsync();
        Assert.DoesNotContain(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
    }

    [Fact]
    public async Task StartAsync_RejectsMissingMonitorRegistrationAndDisposesScope()
    {
        serviceProvider.GetService(typeof(IOutboxArchiveMonitor)).Returns((object?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OutboxArchiveGuard(scopeFactory, logger).StartAsync(CancellationToken.None));

        Assert.Contains(nameof(IOutboxArchiveMonitor), exception.Message);
        await ((IAsyncDisposable)scope).Received(1).DisposeAsync();
        Assert.Empty(monitor.ReceivedCalls());
    }

    [Fact]
    public async Task StopAsync_DoesNotResolveOrCheckMonitorEvenWhenCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await new OutboxArchiveGuard(scopeFactory, logger).StopAsync(cancellation.Token);

        Assert.Empty(scopeFactory.ReceivedCalls());
        Assert.Empty(monitor.ReceivedCalls());
    }
}
