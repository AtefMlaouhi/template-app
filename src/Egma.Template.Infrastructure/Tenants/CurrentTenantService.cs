using Microsoft.AspNetCore.Http;

namespace Egma.Template.Infrastructure.Tenants;

using Egma.Technical.Abstractions.Tenants.Interfaces;
using Egma.Template.Application.Abstractions.Tenants.Interfaces;

public class CurrentTenantService(IHttpContextAccessor httpContextAccessor, ITenantManagementService tenantManagementService) : ICurrentTenantService
{
    private const string TenantIdClaimType = "tid";

    private readonly string? _externalTenantId = httpContextAccessor.HttpContext?.User?.FindFirst(TenantIdClaimType)?.Value;
    private string? _cachedTenantName;

    public string? ExternalTenantId => _externalTenantId;

    public bool HasTenant => !string.IsNullOrWhiteSpace(_externalTenantId);

    public async Task<string?> GetTenantNameAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedTenantName is not null || !HasTenant)
            return _cachedTenantName;

        var tenant = await tenantManagementService.GetByExternalTenantIdAsync(_externalTenantId!, cancellationToken);
        _cachedTenantName = tenant?.Name;
        return _cachedTenantName;
    }
}
