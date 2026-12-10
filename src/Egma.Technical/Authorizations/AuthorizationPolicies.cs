namespace Egma.Technical.Authorizations;

public static class AuthorizationPolicies
{
    [PolicyConfig(IsMinimumPolicy = true)]
    public const string Reader = "Policy.Reader";
    public const string User = "Policy.User";
    public const string Admin = "Policy.Admin";
}