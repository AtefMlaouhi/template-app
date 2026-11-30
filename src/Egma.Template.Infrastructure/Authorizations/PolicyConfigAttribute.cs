namespace Egma.Template.Infrastructure.Authorizations;

[ExcludeFromCodeCoverage]
[AttributeUsage(AttributeTargets.Field)]
public class PolicyConfigAttribute : Attribute
{
    public bool IsMinimumPolicy { get; set; }
}