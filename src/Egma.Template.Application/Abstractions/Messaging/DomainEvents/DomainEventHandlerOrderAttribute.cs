namespace Egma.Template.Application.Abstractions.Messaging.DomainEvents;

/// <summary>
/// Position of a handler among the handlers of the same event (ascending; 0 when omitted).
/// Handlers with the same order run by type full name, never by assembly scan order.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class DomainEventHandlerOrderAttribute(int order) : Attribute
{
    /// <summary>Translation to integration events: after every business handler of the same event.</summary>
    public const int IntegrationEvents = int.MaxValue;

    public int Order { get; } = order;
}
