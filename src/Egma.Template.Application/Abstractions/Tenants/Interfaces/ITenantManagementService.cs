namespace Egma.Template.Application.Abstractions.Tenants.Interfaces;

using Egma.Template.Domain.Tenants;

public interface ITenantManagementService
{
    Task<IReadOnlyList<Tenant>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Tenant?> GetByExternalTenantIdAsync(string externalTenantId, CancellationToken cancellationToken = default);
    Task<ErrorOr<Tenant>> RegisterAsync(string externalTenantId, string name, CancellationToken cancellationToken = default);
    Task<ErrorOr<Success>> DeactivateAsync(string externalTenantId, CancellationToken cancellationToken = default);
    Task<ErrorOr<Success>> ActivateAsync(string externalTenantId, CancellationToken cancellationToken = default);
}