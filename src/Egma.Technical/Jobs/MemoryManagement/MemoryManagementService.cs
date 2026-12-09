using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Jobs.MemoryManagement;

/// <summary>
/// Implementation of the memory management service.
/// </summary>
public partial class MemoryManagementService : IMemoryManagementService
{
    private readonly ILogger<MemoryManagementService> _logger;
    private readonly Func<Process> _getCurrentProcess;
    private readonly Func<long> _getManagedMemory;
    private long _lastWorkingSet;
    private long _lastPrivateMemory;

    public MemoryManagementService(ILogger<MemoryManagementService> logger)
        : this(logger, Process.GetCurrentProcess, () => GC.GetTotalMemory(false))
    {
    }

    internal MemoryManagementService(
        ILogger<MemoryManagementService> logger,
        Func<Process> getCurrentProcess,
        Func<long> getManagedMemory)
    {
        _logger = logger;
        _getCurrentProcess = getCurrentProcess;
        _getManagedMemory = getManagedMemory;
        var process = _getCurrentProcess();
        _lastWorkingSet = process.WorkingSet64;
        _lastPrivateMemory = process.PrivateMemorySize64;
    }

    public async Task AnalyzeAndCleanMemoryAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            var beforeManagedMemory = _getManagedMemory();
            var beforeHeapSize = GC.GetGCMemoryInfo().HeapSizeBytes;

            LogAnalysisStarted(_logger, beforeManagedMemory / 1024 / 1024, beforeHeapSize / 1024 / 1024);

            // 1. Wait for pending async tasks
            await Task.Delay(100, ct);

            // 2. Collect generations 0, 1, 2
            LogGarbageCollection(_logger);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive);
            await Task.Delay(50, ct);

            // 3. Second collection to clean finalizers
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(50, ct);

            // 4. Compile pending JIT methods
            LogCompactingHeap(_logger);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
            await Task.Delay(50, ct);

            sw.Stop();

            // Analyze results
            var afterManagedMemory = _getManagedMemory();
            var afterHeapSize = GC.GetGCMemoryInfo().HeapSizeBytes;

            var managedMemoryFreed = beforeManagedMemory - afterManagedMemory;
            var heapSizeReduced = beforeHeapSize - afterHeapSize;

            LogAnalysisCompleted(
                _logger,
                beforeManagedMemory / 1024 / 1024,
                afterManagedMemory / 1024 / 1024,
                managedMemoryFreed / 1024 / 1024,
                beforeHeapSize / 1024 / 1024,
                afterHeapSize / 1024 / 1024,
                heapSizeReduced / 1024 / 1024,
                sw.ElapsedMilliseconds);

            // Update previous values
            _lastWorkingSet = afterManagedMemory;
            _lastPrivateMemory = afterHeapSize;

            // Alert if memory is high
            if (afterManagedMemory > 500 * 1024 * 1024)
            {
                LogHighMemoryWarning(_logger, afterManagedMemory / 1024 / 1024);
            }
        }
        catch (OperationCanceledException)
        {
            LogAnalysisCancelled(_logger);
        }
        catch (Exception ex)
        {
            LogAnalysisError(_logger, ex);
            throw;
        }
    }

    public MemoryStatistics GetMemoryStatistics()
    {
        var sw = Stopwatch.StartNew();

        try
        {
            var managedMemory = _getManagedMemory();
            var heapSize = GC.GetGCMemoryInfo().HeapSizeBytes;
            var process = _getCurrentProcess();
            var workingSet = process.WorkingSet64;

            sw.Stop();

            return new MemoryStatistics
            {
                WorkingSetBytes = workingSet,
                PrivateMemoryBytes = heapSize,
                PeakWorkingSetBytes = process.PeakWorkingSet64,
                ManagedMemoryBytes = managedMemory,
                BytesFreed = _lastWorkingSet > managedMemory ? _lastWorkingSet - managedMemory : 0,
                BytesAnalyzed = managedMemory,
                Timestamp = DateTime.UtcNow,
                AnalysisDuration = sw.Elapsed
            };
        }
        catch (Exception ex)
        {
            LogStatisticsRetrievalError(_logger, ex);
            throw;
        }
    }

    /// <summary>
    /// Trims the unused working set of the process.
    /// This operation releases non-essential memory to the operating system.
    /// Note: This operation is only available on Windows via P/Invoke.
    /// </summary>
    private static void TrimWorkingSet(Process process)
        => TrimWorkingSet(process, RuntimeInformation.IsOSPlatform(OSPlatform.Windows));

    internal static void TrimWorkingSet(Process process, bool isWindows)
        => TrimWorkingSet(process, isWindows, TrimProcessWorkingSet);

    internal static void TrimWorkingSet(Process process, bool isWindows, Func<Process, bool> trimProcessWorkingSet)
    {
        try
        {
            if (isWindows)
            {
                trimProcessWorkingSet(process);
            }
        }
        catch (Exception)
        {
            // Ignore trimming errors (may fail depending on permissions)
        }
    }

    private static bool TrimProcessWorkingSet(Process process) =>
        PInvoke.SetProcessWorkingSetSize(
            process.Handle,
            new IntPtr(-1),
            new IntPtr(-1));

    // LoggerMessage methods for performance (CA1848 compliance)

    [LoggerMessage(Level = LogLevel.Information, Message = "🔍 Memory analysis started - ManagedMemory: {ManagedMemoryMB}MB, HeapSize: {HeapSizeMB}MB")]
    private static partial void LogAnalysisStarted(ILogger logger, long managedMemoryMB, long heapSizeMB);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Garbage collection (Generation 2)")]
    private static partial void LogGarbageCollection(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Heap compaction and finalization")]
    private static partial void LogCompactingHeap(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Memory analysis completed - ManagedMemory: {ManagedBefore}MB → {ManagedAfter}MB ({ManagedFreed}MB freed) | HeapSize: {HeapBefore}MB → {HeapAfter}MB ({HeapFreed}MB reduced) | Duration: {Duration}ms")]
    private static partial void LogAnalysisCompleted(
        ILogger logger,
        long managedBefore,
        long managedAfter,
        long managedFreed,
        long heapBefore,
        long heapAfter,
        long heapFreed,
        long duration);

    [LoggerMessage(Level = LogLevel.Warning, Message = "⚠️ High managed memory: {ManagedMemoryMB}MB. Full GC collection recommended")]
    private static partial void LogHighMemoryWarning(ILogger logger, long managedMemoryMB);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Memory analysis cancelled")]
    private static partial void LogAnalysisCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Error during memory analysis")]
    private static partial void LogAnalysisError(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error retrieving memory statistics")]
    private static partial void LogStatisticsRetrievalError(ILogger logger, Exception exception);
}
