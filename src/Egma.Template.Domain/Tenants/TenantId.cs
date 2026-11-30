namespace Egma.Template.Domain.Tenants;

public readonly record struct TenantId(Guid Value)
{
    internal static TenantId Create() => new(Guid.NewGuid());
    public static TenantId Create(Guid value) => new(value);
}
