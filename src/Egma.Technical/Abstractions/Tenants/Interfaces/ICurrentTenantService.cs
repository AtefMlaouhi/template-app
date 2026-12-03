namespace Egma.Technical.Abstractions.Tenants.Interfaces;

public interface ICurrentTenantService
{
    string? ExternalTenantId { get; }
    bool HasTenant { get; }
    Task<string?> GetTenantNameAsync(CancellationToken cancellationToken = default);
}