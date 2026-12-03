namespace Egma.Technical.Domain.Core.Interfaces;

public interface IDomainEvent
{
    Guid Id { get; }
}