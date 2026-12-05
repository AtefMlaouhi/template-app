namespace Egma.Technical.Tests.Jobs;

using Egma.Technical.Jobs;
using Egma.Technical.Jobs.MemoryManagement;
using Microsoft.Extensions.Logging;
using Xunit;

public class MemoryManagementServiceTests
{
    private readonly ILogger<MemoryManagementService> _logger;

    public MemoryManagementServiceTests()
    {
        _logger = new XUnitLogger<MemoryManagementService>();
    }

    [Fact]
    public void Constructor_InitializesService_WithValidLogger()
    {
        // Act
        var service = new MemoryManagementService(_logger);

        // Assert
        Assert.NotNull(service);
    }

    [Fact]
    public async Task AnalyzeAndCleanMemoryAsync_ExecutesSuccessfully_WithoutCancellation()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);
        var ct = CancellationToken.None;

        // Act
        await service.AnalyzeAndCleanMemoryAsync(ct);

        // Assert - if no exception is thrown, the test passes
        Assert.True(true);
    }

    [Fact]
    public async Task AnalyzeAndCleanMemoryAsync_HandlesOperationCanceledException_WhenCancellationRequested()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);
        var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert - should not throw, but handle cancellation gracefully
        await service.AnalyzeAndCleanMemoryAsync(cts.Token);
    }

    [Fact]
    public void GetMemoryStatistics_ReturnsValidStatistics_WhenCalled()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);

        // Act
        var stats = service.GetMemoryStatistics();

        // Assert
        Assert.NotNull(stats);
        Assert.True(stats.WorkingSetBytes >= 0, "WorkingSet should be non-negative");
        Assert.True(stats.PrivateMemoryBytes >= 0, "PrivateMemory should be non-negative");
        Assert.True(stats.PeakWorkingSetBytes >= 0, "PeakWorkingSet should be non-negative");
        Assert.True(stats.ManagedMemoryBytes >= 0, "ManagedMemory should be non-negative");
        Assert.NotEqual(DateTime.MinValue, stats.Timestamp);
        Assert.True(stats.AnalysisDuration.TotalMilliseconds >= 0);
        // At least one memory metric should be non-zero
        Assert.True(stats.WorkingSetBytes > 0 || stats.PrivateMemoryBytes > 0 || stats.ManagedMemoryBytes > 0,
            "At least one memory metric should be greater than 0");
    }

    [Fact]
    public void GetMemoryStatistics_ReturnsConsistentValues_OnMultipleCalls()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);

        // Act
        var stats1 = service.GetMemoryStatistics();
        var stats2 = service.GetMemoryStatistics();

        // Assert
        Assert.True(stats1.WorkingSetBytes > 0);
        Assert.True(stats2.WorkingSetBytes > 0);
        // Values might vary slightly, but should be in reasonable range
        Assert.True(Math.Abs(stats1.WorkingSetBytes - stats2.WorkingSetBytes) < 10 * 1024 * 1024); // Within 10MB
    }

    [Fact]
    public async Task AnalyzeAndCleanMemoryAsync_UpdatesLastMemoryValues_AfterAnalysis()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);
        var beforeStats = service.GetMemoryStatistics();

        // Act
        await service.AnalyzeAndCleanMemoryAsync(CancellationToken.None);
        var afterStats = service.GetMemoryStatistics();

        // Assert
        Assert.NotNull(beforeStats);
        Assert.NotNull(afterStats);
        // Bytes freed should be tracked after analysis
        Assert.True(afterStats.BytesAnalyzed > 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task AnalyzeAndCleanMemoryAsync_ExecutesMultipleTimes_WithoutErrors(int iterations)
    {
        // Arrange
        var service = new MemoryManagementService(_logger);

        // Act & Assert
        for (int i = 0; i < iterations; i++)
        {
            await service.AnalyzeAndCleanMemoryAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void GetMemoryStatistics_IncludesTimestampInUtc_AlwaysGreaterThanOrEqualToNow()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);
        var beforeTime = DateTime.UtcNow;

        // Act
        var stats = service.GetMemoryStatistics();
        var afterTime = DateTime.UtcNow;

        // Assert
        Assert.NotEqual(DateTime.MinValue, stats.Timestamp);
        Assert.True(stats.Timestamp.Kind == DateTimeKind.Utc);
        Assert.True(stats.Timestamp >= beforeTime && stats.Timestamp <= afterTime.AddSeconds(1));
    }

    [Fact]
    public async Task AnalyzeAndCleanMemoryAsync_RunsAsync_WithoutBlockingCaller()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);

        // Act
        var task = service.AnalyzeAndCleanMemoryAsync(CancellationToken.None);
        var completed = await Task.WhenAny(task, Task.Delay(5000)); // 5 second timeout

        // Assert - Should complete before timeout
        Assert.Equal(task, completed);
    }

    [Fact]
    public void MemoryStatistics_HasAllRequiredProperties_Initialized()
    {
        // Arrange & Act
        var stats = new MemoryStatistics
        {
            WorkingSetBytes = 100,
            PrivateMemoryBytes = 200,
            PeakWorkingSetBytes = 300,
            ManagedMemoryBytes = 400,
            Timestamp = DateTime.UtcNow,
            BytesFreed = 50,
            BytesAnalyzed = 500,
            AnalysisDuration = TimeSpan.FromMilliseconds(100)
        };

        // Assert
        Assert.Equal(100, stats.WorkingSetBytes);
        Assert.Equal(200, stats.PrivateMemoryBytes);
        Assert.Equal(300, stats.PeakWorkingSetBytes);
        Assert.Equal(400, stats.ManagedMemoryBytes);
        Assert.NotEqual(DateTime.MinValue, stats.Timestamp);
        Assert.Equal(50, stats.BytesFreed);
        Assert.Equal(500, stats.BytesAnalyzed);
        Assert.Equal(TimeSpan.FromMilliseconds(100), stats.AnalysisDuration);
    }

    [Fact]
    public async Task AnalyzeAndCleanMemoryAsync_WithCancellationToken_CancelsGracefully()
    {
        // Arrange
        var service = new MemoryManagementService(_logger);
        var cts = new CancellationTokenSource();

        // Schedule cancellation after a short delay
        _ = Task.Run(async () =>
        {
            await Task.Delay(100);
            cts.Cancel();
        });

        // Act & Assert - should not throw, operation should complete or be cancelled
        await service.AnalyzeAndCleanMemoryAsync(cts.Token);
    }
}
