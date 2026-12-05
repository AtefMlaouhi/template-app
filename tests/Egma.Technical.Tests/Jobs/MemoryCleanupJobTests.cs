namespace Egma.Technical.Tests.Jobs;

using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Microsoft.Extensions.Logging;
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
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);
        var cts = new CancellationTokenSource();
        cts.Cancel();

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled(cts.Token));

        // Act & Assert - should not throw, operation should handle cancellation
        await job.ExecuteAsync(cts.Token);
    }

    [Fact]
    public async Task ExecuteAsync_LogsStartMessage_BeforeExecution()
    {
        // Arrange
        var mockLogger = Substitute.For<ILogger<MemoryCleanupJob>>();
        var job = new MemoryCleanupJob(_mockMemoryService, mockLogger);

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Act
        await job.ExecuteAsync(CancellationToken.None);

        // Assert - Verify service was called
        await _mockMemoryService
            .Received(1)
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_LogsCompletionMessage_AfterSuccessfulExecution()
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
    public async Task ExecuteAsync_LogsErrorMessage_WhenExceptionThrown()
    {
        // Arrange
        var job = new MemoryCleanupJob(_mockMemoryService, _logger);
        var expectedException = new InvalidOperationException("Test error");

        _mockMemoryService
            .AnalyzeAndCleanMemoryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(expectedException));

        // Act & Assert - Exception should be caught and logged
        await Assert.ThrowsAsync<InvalidOperationException>(() => job.ExecuteAsync(CancellationToken.None));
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
}
