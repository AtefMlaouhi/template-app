namespace Egma.Technical.Tests.Jobs;

using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Microsoft.Extensions.Logging;
using NSubstitute.Core;
using NSubstitute;
using Xunit;

public class MemoryCleanupJobTests
{
    private readonly IMemoryManagementService _mockMemoryService;
    private readonly ILogger<MemoryCleanupJob> _logger;

    public MemoryCleanupJobTests()
    {
        _mockMemoryService = Substitute.For<IMemoryManagementService>();
        _logger = new XUnitLogger<MemoryCleanupJob>();
    }

    [Fact]
    public void Constructor_InitializesJob_WithValidDependencies()
    {
        // Act
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);

        // Assert
        Assert.NotNull(job);
    }

    [Fact]
    public async Task ExecuteAsync_CallsMemoryService_WhenExecuted()
    {
        // Arrange
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);
        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await job.ExecuteAsync(CancellationToken.None);

        // Assert
        await _mockMemoryService
            .Received(1)
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_PassesCancellationToken_ToMemoryService()
    {
        // Arrange
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);
        var cts = new CancellationTokenSource();
        
        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await job.ExecuteAsync(cts.Token);

        // Assert
        await _mockMemoryService
            .Received(1)
            .AnalyzeAndCleanMemoryAsync(cts.Token);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesCancellation_GracefullyWhenCancelled()
    {
        // Arrange
        var logger = CreateLogger();
        var job = new MemoryCleanupJob(_mockMemoryService, logger);
        var cts = new CancellationTokenSource();
        cts.Cancel();

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled(cts.Token));

        // Act & Assert - should not throw, operation should handle cancellation
        await job.ExecuteAsync(cts.Token);

        var log = Assert.Single(GetLogCalls(logger), call =>
            call.GetArguments()[2]?.ToString()?.Contains("Memory cleanup cancelled", StringComparison.Ordinal) == true);
        Assert.Equal(LogLevel.Information, log.GetArguments()[0]);
    }

    [Fact]
    public async Task ExecuteAsync_LogsStartMessage_BeforeExecution()
    {
        // Arrange
        var logger = CreateLogger();
        var job = new MemoryCleanupJob(_mockMemoryService, logger);
        var startWasLoggedBeforeAnalysis = false;

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                startWasLoggedBeforeAnalysis = GetLogCalls(logger)
                    .Any(call => call.GetArguments()[2]?.ToString()?.Contains(
                        "Scheduled memory cleanup started",
                        StringComparison.Ordinal) == true);
                return Task.CompletedTask;
            });

        // Act
        await job.ExecuteAsync(CancellationToken.None);

        // Assert
        Assert.True(startWasLoggedBeforeAnalysis);
        await _mockMemoryService
            .Received(1)
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_LogsFinalStatistics_AfterSuccessfulExecution()
    {
        var logger = CreateLogger();
        var job = new MemoryCleanupJob(_mockMemoryService, logger);
        var statistics = new MemoryStatistics
        {
            WorkingSetBytes = 12L * 1024 * 1024,
            PrivateMemoryBytes = 8L * 1024 * 1024,
            ManagedMemoryBytes = 5L * 1024 * 1024,
            BytesFreed = 2L * 1024 * 1024
        };
        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _mockMemoryService.GetMemoryStatistics().Returns(statistics);

        await job.ExecuteAsync(CancellationToken.None);

        var logs = GetLogCalls(logger);
        Assert.Equal(2, logs.Count);
        Assert.All(logs, call => Assert.Equal(LogLevel.Information, call.GetArguments()[0]));
        var finalStatistics = GetLogState(logs[1]);
        Assert.Contains(finalStatistics, value => value.Key == "WorkingSetMB" && Equals(value.Value, 12L));
        Assert.Contains(finalStatistics, value => value.Key == "PrivateMemoryMB" && Equals(value.Value, 8L));
        Assert.Contains(finalStatistics, value => value.Key == "ManagedMemoryMB" && Equals(value.Value, 5L));
        Assert.Contains(finalStatistics, value => value.Key == "FreedMB" && Equals(value.Value, 2L));
    }

    [Fact]
    public async Task ExecuteAsync_SkipsFinalStatisticsWhenTheyAreUnavailable()
    {
        var logger = CreateLogger();
        var job = new MemoryCleanupJob(_mockMemoryService, logger);
        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _mockMemoryService.GetMemoryStatistics().Returns((MemoryStatistics)null!);

        await job.ExecuteAsync(CancellationToken.None);

        var log = Assert.Single(GetLogCalls(logger));
        Assert.Contains("Scheduled memory cleanup started", log.GetArguments()[2]?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_LogsAndRethrowsStatisticsFailure()
    {
        var logger = CreateLogger();
        var job = new MemoryCleanupJob(_mockMemoryService, logger);
        var failure = new InvalidOperationException("Statistics unavailable");
        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _mockMemoryService.GetMemoryStatistics().Returns(_ => throw failure);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => job.ExecuteAsync(CancellationToken.None));

        Assert.Same(failure, actual);
        var log = Assert.Single(GetLogCalls(logger), call => call.GetArguments()[0] is LogLevel.Error);
        Assert.Same(failure, log.GetArguments()[3]);
    }

    [Fact]
    public async Task ExecuteAsync_LogsErrorMessage_WhenExceptionThrown()
    {
        // Arrange
        var logger = CreateLogger();
        var job = new MemoryCleanupJob(_mockMemoryService, logger);
        var expectedException = new InvalidOperationException("Test error");

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(expectedException));

        // Act & Assert - Exception should be caught and logged
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => job.ExecuteAsync(CancellationToken.None));

        Assert.Same(expectedException, actual);
        var log = Assert.Single(GetLogCalls(logger), call => call.GetArguments()[0] is LogLevel.Error);
        Assert.Same(expectedException, log.GetArguments()[3]);
    }

    [Fact]
    public async Task ExecuteAsync_AllowsMultipleExecutions_InSequence()
    {
        // Arrange
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await job.ExecuteAsync(CancellationToken.None);
        await job.ExecuteAsync(CancellationToken.None);
        await job.ExecuteAsync(CancellationToken.None);

        // Assert
        await _mockMemoryService
            .Received(3)
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ExecutesAsynchronously_WithoutBlockingThread()
    {
        // Arrange
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);
        var executionStarted = false;
        var executionCompleted = false;

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                executionStarted = true;
                await Task.Delay(100);
                executionCompleted = true;
            });

        // Act
        var task = job.ExecuteAsync(CancellationToken.None);
        Assert.True(executionStarted);
        Assert.False(executionCompleted);

        await task;
        Assert.True(executionCompleted);

        // Assert - successful async execution
        Assert.True(task.IsCompletedSuccessfully);
    }

    private static ILogger<MemoryCleanupJob> CreateLogger()
    {
        var logger = Substitute.For<ILogger<MemoryCleanupJob>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        return logger;
    }

    private static List<ICall> GetLogCalls(ILogger logger) =>
        logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log)).ToList();

    private static IEnumerable<KeyValuePair<string, object?>> GetLogState(ICall call) =>
        Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(call.GetArguments()[2]);
}
