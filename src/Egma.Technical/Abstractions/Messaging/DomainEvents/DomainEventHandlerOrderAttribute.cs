namespace Egma.Technical.Abstractions.Messaging.DomainEvents;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class DomainEventHandlerOrderAttribute(int order) : Attribute
{
    public const int IntegrationEvents = int.MaxValue;

    public int Order { get; } = order;
}
