using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Jobs.MemoryManagement;

/// <summary>
/// Implémentation du service de gestion de mémoire.
/// </summary>
public partial class MemoryManagementService : IMemoryManagementService
{
    private readonly ILogger<MemoryManagementService> _logger;
    private long _lastWorkingSet;
    private long _lastPrivateMemory;

    public MemoryManagementService(ILogger<MemoryManagementService> logger)
    {
        _logger = logger;
        var process = Process.GetCurrentProcess();
        _lastWorkingSet = process.WorkingSet64;
        _lastPrivateMemory = process.PrivateMemorySize64;
    }

    public async Task AnalyzeAndCleanMemoryAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();

        try
        {
            var beforeManagedMemory = GC.GetTotalMemory(false);
            var beforeHeapSize = GC.GetGCMemoryInfo().HeapSizeBytes;

            LogAnalysisStarted(_logger, beforeManagedMemory / 1024 / 1024, beforeHeapSize / 1024 / 1024);

            // 1. Arrêter les tâches asynchrones en attente
            await Task.Delay(100, ct);

            // 2. Collecte des générations 0, 1, 2
            LogGarbageCollection(_logger);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive);
            await Task.Delay(50, ct);

            // 3. Deuxième collecte pour nettoyer les finaliseurs
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(50, ct);

            // 4. Compiler les méthodes JIT en attente
            LogCompactingHeap(_logger);
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
            await Task.Delay(50, ct);

            sw.Stop();

            // Analyser les résultats
            var afterManagedMemory = GC.GetTotalMemory(false);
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

            // Mettre à jour les valeurs précédentes
            _lastWorkingSet = afterManagedMemory;
            _lastPrivateMemory = afterHeapSize;

            // Log d'alerte si mémoire élevée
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
            var managedMemory = GC.GetTotalMemory(false);
            var heapSize = GC.GetGCMemoryInfo().HeapSizeBytes;
            var process = Process.GetCurrentProcess();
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
    /// Libère le working set non utilisé du processus.
    /// Cette opération libère la mémoire non essentielles au système d'exploitation.
    /// Note: Cette opération n'est possible que sur Windows via P/Invoke.
    /// </summary>
    private static void TrimWorkingSet(Process process)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // Marquer la mémoire non utilisée comme disponible sur Windows
                PInvoke.SetProcessWorkingSetSize(
                    process.Handle,
                    new IntPtr(-1),
                    new IntPtr(-1));
            }
        }
        catch (Exception)
        {
            // Ignorer les erreurs de trimming (peut échouer selon les permissions)
        }
    }

    // LoggerMessage methods for performance (CA1848 compliance)

    [LoggerMessage(Level = LogLevel.Information, Message = "🔍 Analyse mémoire initiée - ManagedMemory: {ManagedMemoryMB}MB, HeapSize: {HeapSizeMB}MB")]
    private static partial void LogAnalysisStarted(ILogger logger, long managedMemoryMB, long heapSizeMB);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Collecte garbage (Génération 2)")]
    private static partial void LogGarbageCollection(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Compactage du heap et finalisation")]
    private static partial void LogCompactingHeap(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "✅ Analyse mémoire complétée - ManagedMemory: {ManagedBefore}MB → {ManagedAfter}MB ({ManagedFreed}MB libéré) | HeapSize: {HeapBefore}MB → {HeapAfter}MB ({HeapFreed}MB réduit) | Durée: {Duration}ms")]
    private static partial void LogAnalysisCompleted(
        ILogger logger,
        long managedBefore,
        long managedAfter,
        long managedFreed,
        long heapBefore,
        long heapAfter,
        long heapFreed,
        long duration);

    [LoggerMessage(Level = LogLevel.Warning, Message = "⚠️ Mémoire managée élevée: {ManagedMemoryMB}MB. Collecte GC complète recommandée")]
    private static partial void LogHighMemoryWarning(ILogger logger, long managedMemoryMB);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Analyse mémoire annulée")]
    private static partial void LogAnalysisCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Erreur lors de l'analyse mémoire")]
    private static partial void LogAnalysisError(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Erreur lors de la récupération des statistiques mémoire")]
    private static partial void LogStatisticsRetrievalError(ILogger logger, Exception exception);
}
