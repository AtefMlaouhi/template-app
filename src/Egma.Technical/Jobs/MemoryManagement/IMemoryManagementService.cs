namespace Egma.Technical.Jobs.MemoryManagement;

public interface IMemoryManagementService
{
    Task AnalyzeAndCleanMemoryAsync(CancellationToken ct);
    
    MemoryStatistics GetMemoryStatistics();
}
