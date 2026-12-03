namespace Egma.Template.Infrastructure.Tenants;

using Database;
using Egma.Template.Application.Abstractions.Tenants.Interfaces;
using Domain.Tenants;

public class TenantManagementService(AppDbContext dbContext) : ITenantManagementService
{
    public async Task<IReadOnlyList<Tenant>> GetAllAsync(CancellationToken cancellationToken = default)
        => await dbContext.Tenants.ToListAsync(cancellationToken);

    public async Task<Tenant?> GetByExternalTenantIdAsync(string externalTenantId, CancellationToken cancellationToken = default)
        => await dbContext.Tenants.FirstOrDefaultAsync(t => t.ExternalTenantId == externalTenantId, cancellationToken);

    public async Task<ErrorOr<Tenant>> RegisterAsync(string externalTenantId, string name, CancellationToken cancellationToken = default)
    {
        var existingTenant = await GetByExternalTenantIdAsync(externalTenantId, cancellationToken);
        if (existingTenant is not null)
            return existingTenant;

        return await Tenant.Prepare(externalTenantId, name)
            .ThenDoAsync(async tenant =>
            {
                dbContext.Tenants.Add(tenant);
                await dbContext.SaveChangesAsync(cancellationToken);
            });
    }

    public async Task<ErrorOr<Success>> DeactivateAsync(string externalTenantId, CancellationToken cancellationToken = default)
    {
        var tenant = await GetByExternalTenantIdAsync(externalTenantId, cancellationToken);
        if (tenant is null)
            return TenantErrors.NotFound;

        tenant.Deactivate();
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success;
    }

    public async Task<ErrorOr<Success>> ActivateAsync(string externalTenantId, CancellationToken cancellationToken = default)
    {
        var tenant = await GetByExternalTenantIdAsync(externalTenantId, cancellationToken);
        if (tenant is null)
            return TenantErrors.NotFound;

        tenant.Activate();
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success;
    }
}
