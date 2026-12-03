namespace Egma.Template.Domain.Tenants;

using Egma.Technical.Domain.Core;
using Egma.Technical.Domain.Core.Interfaces;

/// <summary>A tenant (e.g. one Azure AD organization) that owns and isolates its own data.</summary>
public class Tenant : Entity<TenantId>, IAggregateRoot
{
    public string ExternalTenantId { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    protected Tenant() : base(TenantId.Create()) { }

    private Tenant(TenantId id, string externalTenantId, string name, bool isActive) : base(id)
    {
        ExternalTenantId = externalTenantId;
        Name = name;
        IsActive = isActive;
    }

    public static ErrorOr<Tenant> Prepare(string? externalTenantId, string? name)
    {
        if (string.IsNullOrWhiteSpace(externalTenantId))
            return TenantErrors.ExternalTenantIdRequired;

        if (string.IsNullOrWhiteSpace(name))
            return TenantErrors.NameRequired;

        return new Tenant(TenantId.Create(), externalTenantId, name, isActive: true);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
