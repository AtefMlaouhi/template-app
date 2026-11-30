namespace Egma.Template.Infrastructure.Authorizations;

[ExcludeFromCodeCoverage]
public class PolicyConfigParam
{
    public string Name { get; set; }
    public string Value { get; set; }
    public string[] Roles { get; set; }
    public bool IsMinimumPolicy { get; set; }

    public override string ToString()
        => $"{Name} - [{string.Join(',', Roles)}] - {IsMinimumPolicy}";
}