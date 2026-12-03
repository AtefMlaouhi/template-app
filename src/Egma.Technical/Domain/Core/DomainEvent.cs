namespace Egma.Technical.Domain.Core;

using Interfaces;

public class DomainEvent : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
}