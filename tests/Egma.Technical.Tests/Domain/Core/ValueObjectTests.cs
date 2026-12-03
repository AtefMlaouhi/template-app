using Egma.Technical.Domain.Core;

namespace Egma.Technical.Tests.Domain.Core;

public class ValueObjectTests
{
    [Fact]
    public void ValueObject_UsesStructuralEqualityAndHashCodesForNestedCollections()
    {
        var first = new TestValue("name", new[] { new[] { 1, 2 }, new[] { 3 } });
        var equal = new TestValue("name", new[] { new[] { 1, 2 }, new[] { 3 } });
        var differentValue = new TestValue("name", new[] { new[] { 1, 2 }, new[] { 4 } });
        var differentLength = new TestValue("name", new[] { new[] { 1, 2 } });
        var differentName = new TestValue("NAME", new[] { new[] { 1, 2 }, new[] { 3 } });

        Assert.True(first == equal);
        Assert.Equal(first.GetHashCode(), equal.GetHashCode());
        Assert.True(first != differentValue);
        Assert.True(first != differentLength);
        Assert.True(first != differentName);
        Assert.False(first.Equals(null));
        Assert.False(first.Equals(new OtherValue()));
    }

    [Fact]
    public void ValueObject_HandlesNullsAndDifferentComponentShapes()
    {
        ValueObject? missing = null;
        var first = new FlexibleValue([null!, new object[] { "ab", null! }]);
        var equal = new FlexibleValue([null!, new object[] { "ab", null! }]);
        var differentNull = new FlexibleValue(["not-null", new object[] { "ab", null! }]);
        var differentNestedValue = new FlexibleValue([null!, new object[] { "ab", "value" }]);
        var differentLength = new FlexibleValue([null!, new object[] { "ab" }]);
        var differentString = new FlexibleValue([null!, new object[] { "AB", null! }]);

        Assert.True(missing == null);
        Assert.True(missing != first);
        Assert.True(first != missing);
        Assert.True(first.Equals((object)first));
        Assert.Equal(first, equal);
        Assert.Equal(first.GetHashCode(), equal.GetHashCode());
        Assert.NotEqual(first, differentNull);
        Assert.NotEqual(first, differentNestedValue);
        Assert.NotEqual(first, differentLength);
        Assert.NotEqual(first, differentString);
        Assert.False(first.Equals((object?)null));
        Assert.False(first.Equals((object)new OtherValue()));
    }

    private sealed class TestValue(string name, int[][] values) : ValueObject
    {
        protected override IEnumerable<object> GetEqualityComponents() => [name, values];
    }

    private sealed class OtherValue : ValueObject
    {
        protected override IEnumerable<object> GetEqualityComponents() => [];
    }

    private sealed class FlexibleValue(object[] values) : ValueObject
    {
        protected override IEnumerable<object> GetEqualityComponents() => values;
    }
}
