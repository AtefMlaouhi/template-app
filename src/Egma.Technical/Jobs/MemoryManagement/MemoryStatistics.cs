namespace Egma.Technical.Jobs.MemoryManagement;

/// <summary>
/// Statistiques de mémoire du processus.
/// </summary>
public class MemoryStatistics
{
    public long WorkingSetBytes { get; set; }
    public long PrivateMemoryBytes { get; set; }
    public long PeakWorkingSetBytes { get; set; }
    public long ManagedMemoryBytes { get; set; }
    public DateTime Timestamp { get; set; }
    public long BytesFreed { get; set; }
    public long BytesAnalyzed { get; set; }
    public TimeSpan AnalysisDuration { get; set; }
}
