namespace Egma.Technical.Jobs.MemoryManagement;

/// <summary>
/// Service de gestion et d'analyse de la mémoire.
/// Détecte et libère la mémoire morte de façon sécurisée.
/// </summary>
public interface IMemoryManagementService
{
    /// <summary>
    /// Analyse la mémoire et libère la mémoire morte.
    /// </summary>
    Task AnalyzeAndCleanMemoryAsync(CancellationToken ct);
    
    /// <summary>
    /// Obtient les statistiques actuelles de mémoire.
    /// </summary>
    MemoryStatistics GetMemoryStatistics();
}
