namespace Egma.Template.Infrastructure.Authorizations;

[ExcludeFromCodeCoverage]
public static class AuthorizationPolicies
{
    /// <summary>Default policy of every endpoint (fallback): read access.</summary>
    [PolicyConfig(IsMinimumPolicy = true)]
    public const string Reader = "Policy.Reader";
    /// <summary>Write access.</summary>
    public const string User = "Policy.User";
    /// <summary>Administration (outbox archive, replay).</summary>
    public const string Admin = "Policy.Admin";
}