namespace Egma.Technical.Jobs.MemoryManagement;

/// <summary>
/// Service for memory management and analysis.
/// Detects and safely releases dead memory.
/// </summary>
public interface IMemoryManagementService
{
    /// <summary>
    /// Analyzes memory and releases dead memory.
    /// </summary>
    Task AnalyzeAndCleanMemoryAsync(CancellationToken ct);
    
    /// <summary>
    /// Gets current memory statistics.
    /// </summary>
    MemoryStatistics GetMemoryStatistics();
}
