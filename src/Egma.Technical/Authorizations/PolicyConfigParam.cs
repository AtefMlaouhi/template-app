namespace Egma.Technical.Authorizations;

public class PolicyConfigParam
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string[] Roles { get; set; } = [];
    public bool IsMinimumPolicy { get; set; }

    public override string ToString()
        => $"{Name} - [{string.Join(',', Roles)}] - {IsMinimumPolicy}";
}