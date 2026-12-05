using Hangfire;
using Microsoft.Extensions.Logging;
using Egma.Technical.Jobs.MemoryManagement;

namespace Egma.Technical.Jobs;

/// <summary>
/// Job Hangfire pour l'analyse et libération de la mémoire morte.
/// S'exécute toutes les 10 minutes.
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
    /// Analyse et nettoie la mémoire.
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

    [LoggerMessage(Level = LogLevel.Information, Message = "🧹 Démarrage du nettoyage mémoire planifié")]
    private static partial void LogCleanupStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "📊 Statistiques finales - WorkingSet: {WorkingSetMB}MB | PrivateMemory: {PrivateMemoryMB}MB | ManagedMemory: {ManagedMemoryMB}MB | Mémoire libérée: {FreedMB}MB")]
    private static partial void LogFinalStatistics(ILogger logger, long workingSetMB, long privateMemoryMB, long managedMemoryMB, long freedMB);

    [LoggerMessage(Level = LogLevel.Information, Message = "⏸️ Nettoyage mémoire annulé")]
    private static partial void LogCleanupCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "❌ Erreur lors du nettoyage mémoire")]
    private static partial void LogCleanupError(ILogger logger, Exception exception);
}

