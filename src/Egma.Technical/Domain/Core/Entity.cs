namespace Egma.Technical.Domain.Core;

using Interfaces;

#pragma warning disable S3875
public abstract class Entity<T>(T id) : Auditable, IHasDomainEvent
{
    public virtual T Id { get; protected set; } = id;

    public override bool Equals(object? obj)
    {
        if (obj is not Entity<T> other)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        if (EqualityComparer<T>.Default.Equals(Id, default) || EqualityComparer<T>.Default.Equals(other.Id, default))
            return false;

        return EqualityComparer<T>.Default.Equals(Id, other.Id);
    }

    public static bool operator ==(Entity<T>? a, Entity<T>? b)
    {
        if (a is null && b is null)
            return true;

        if (a is null || b is null)
            return false;

        return a.Equals(b);
    }

    public static bool operator !=(Entity<T>? a, Entity<T>? b)
    {
        return !(a == b);
    }

    public override int GetHashCode()
    {
        return Id!.GetHashCode();
    }

    private readonly IList<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }

    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }
}
#pragma warning restore S3875
