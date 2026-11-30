namespace Egma.Template.Domain.Tenants;

public static class TenantErrors
{
    public static readonly Error ExternalTenantIdRequired = Error.Validation(
        "Tenant.ExternalTenantIdRequired",
        "An external tenant identifier (e.g. Azure AD tenant id) is required.");

    public static readonly Error NameRequired = Error.Validation(
        "Tenant.NameRequired",
        "A tenant name is required.");

    public static readonly Error NotFound = Error.NotFound(
        "Tenant.NotFound",
        "The tenant was not found.");

    public static readonly Error Inactive = Error.Validation(
        "Tenant.Inactive",
        "The tenant is not active.");
}
