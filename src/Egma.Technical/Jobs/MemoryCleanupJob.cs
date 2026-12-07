using Hangfire;
using Microsoft.Extensions.Logging;
using Egma.Technical.Jobs.MemoryManagement;

namespace Egma.Technical.Jobs;

/// <summary>
/// Hangfire job for analyzing and releasing dead memory.
/// Executes every 10 minutes.
/// </summary>
public partial class MemoryCleanupJob
{
    private readonly IMemoryManagementService _memoryService;
    private readonly ILogger<MemoryCleanupJob> _logger;

    public MemoryCleanupJob(
        IMemoryManagementService memoryService,
        ILogger<MemoryCleanupJob> logger)
    {
        _memoryService = memoryService;
        _logger = logger;
    }

    /// <summary>
    /// Analyzes and cleans memory.
    /// </summary>
    [JobDisplayName("Memory Cleanup - Analyze and Free Dead Memory")]
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        LogCleanupStarted(_logger);

        try
        {
            await _memoryService.AnalyzeAndCleanMemoryAsync(cancellationToken);

            var stats = _memoryService.GetMemoryStatistics();
            if (stats != null)
            {
                LogFinalStatistics(
                    _logger,
                    stats.WorkingSetBytes / 1024 / 1024,
                    stats.PrivateMemoryBytes / 1024 / 1024,
                    stats.ManagedMemoryBytes / 1024 / 1024,
                    stats.BytesFreed / 1024 / 1024);
            }
        }
        catch (OperationCanceledException)
        {
            LogCleanupCancelled(_logger);
        }
        catch (Exception ex)
        {
            LogCleanupError(_logger, ex);
            throw;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "🧹 Scheduled memory cleanup started")]
    private static partial void LogCleanupStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "📊 Final statistics - WorkingSet: {WorkingSetMB}MB | PrivateMemory: {PrivateMemoryMB}MB | ManagedMemory: {ManagedMemoryMB}MB | Memory freed: {FreedMB}MB")]
    private static partial void LogFinalStatistics(ILogger logger, long workingSetMB, long privateMemoryMB, long managedMemoryMB, long freedMB);

    [LoggerMessage(Level = LogLevel.Information, Message = "⏸️ Memory cleanup cancelled")]
    private static partial void LogCleanupCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Error during memory cleanup")]
    private static partial void LogCleanupError(ILogger logger, Exception exception);
}
