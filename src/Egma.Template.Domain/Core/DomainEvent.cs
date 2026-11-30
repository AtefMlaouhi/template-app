namespace Egma.Template.Domain.Core;

using Interfaces;

[ExcludeFromCodeCoverage]
public class DomainEvent : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
}