using Egma.Technical.Domain.Core;

namespace Egma.Technical.Tests.Domain.Core;

public class TypedIdValueBaseTests
{
    [Fact]
    public void TypedId_UsesGuidForEquality()
    {
        var id = Guid.NewGuid();
        var first = new TestId(id);
        var equal = new TestId(id);
        var different = new TestId(Guid.NewGuid());

        Assert.True(first == equal);
        Assert.Equal(first.GetHashCode(), equal.GetHashCode());
        Assert.True(first != different);
        Assert.False(first.Equals(null));
    }

    [Fact]
    public void TypedId_HandlesNullAndOtherTypes()
    {
        TypedIdValueBase? missing = null;
        var id = new TestId(Guid.NewGuid());
        Assert.True(missing == null);
        Assert.True(missing != id);
        Assert.True(id != missing);
        Assert.False(id.Equals("not an id"));
        Assert.True(id.Equals((object)new TestId(id.Value)));
        Assert.False(id.Equals((object?)null));
    }

    private sealed class TestId(Guid id) : TypedIdValueBase(id);
}
