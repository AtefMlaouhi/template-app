using Egma.Technical.Domain.Core;
using Egma.Technical.Domain.Core.Interfaces;

namespace Egma.Technical.Tests.Domain.Core;

public class EntityTests
{
    [Fact]
    public void Entity_UsesIdentityAndTracksDomainEvents()
    {
        var id = Guid.NewGuid();
        var entity = new TestEntity(id);
        var sameId = new TestEntity(id);
        var other = new TestEntity(Guid.NewGuid());
        var domainEvent = new DomainEvent();

        Assert.True(entity == sameId);
        Assert.Equal(entity.GetHashCode(), sameId.GetHashCode());
        Assert.True(entity != other);
        Assert.False(entity.Equals(null));
        entity.AddEvent(domainEvent);
        Assert.Same(domainEvent, Assert.Single(entity.DomainEvents));
        entity.ClearDomainEvents();
        Assert.Empty(entity.DomainEvents);
    }

    [Fact]
    public void Entity_HandlesNullAndReferenceEquality()
    {
        Entity<Guid>? missing = null;
        var first = new TestEntity(Guid.NewGuid());
        Assert.True(missing == null);
        Assert.True(missing != first);
        Assert.True(first != missing);
        Assert.True(first.Equals(first));
        Assert.False(first.Equals("not an entity"));
    }

    [Fact]
    public void Entity_DefaultIdsAreNotEqualUnlessTheyAreTheSameReference()
    {
        var first = new TestIntEntity(0);
        var second = new TestIntEntity(0);

        Assert.True(first.Equals(first));
        Assert.False(first.Equals(second));
        Assert.False(first == second);
        Assert.True(first != second);
        Assert.False(first.Equals(new TestIntEntity(1)));
    }

    private sealed class TestEntity(Guid id) : Entity<Guid>(id)
    {
        public void AddEvent(IDomainEvent domainEvent) => RaiseDomainEvent(domainEvent);
    }

    private sealed class TestIntEntity(int id) : Entity<int>(id)
    {
    }
}
