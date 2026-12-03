namespace Egma.Technical.Authorizations;

[AttributeUsage(AttributeTargets.Field)]
public class PolicyConfigAttribute : Attribute
{
    public bool IsMinimumPolicy { get; set; }
}