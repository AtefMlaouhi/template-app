namespace Egma.Technical.Domain.Core;

using System.Collections;

#pragma warning disable S4035, S1206
public abstract class ValueObject : IEquatable<ValueObject>
{
    protected abstract IEnumerable<object> GetEqualityComponents();

    public override bool Equals(object? obj)
    {
        if (obj is null)
            return false;

        if (GetType() != obj.GetType())
            return false;

        var valueObject = (ValueObject)obj;

        return ComponentsEqual(GetEqualityComponents(), valueObject.GetEqualityComponents());
    }

    public bool Equals(ValueObject? other)
    {
        if (other is null)
            return false;

        if (GetType() != other.GetType())
            return false;

        return ComponentsEqual(GetEqualityComponents(), other.GetEqualityComponents());
    }

    public override int GetHashCode()
    {
        return GetEqualityComponents()
            .Aggregate(1, (current, obj) =>
            {
                unchecked
                {
                    return current * 23 + ComponentHashCode(obj);
                }
            });
    }

    private static bool ComponentsEqual(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left is null || right is null)
            return false;

        if (left is string || right is string)
            return left.Equals(right);

        if (left is IEnumerable leftItems && right is IEnumerable rightItems)
        {
            var leftEnumerator = leftItems.GetEnumerator();
            var rightEnumerator = rightItems.GetEnumerator();
            while (true)
            {
                var leftHasNext = leftEnumerator.MoveNext();
                var rightHasNext = rightEnumerator.MoveNext();
                if (leftHasNext != rightHasNext)
                    return false;
                if (!leftHasNext)
                    return true;
                if (!ComponentsEqual(leftEnumerator.Current, rightEnumerator.Current))
                    return false;
            }
        }

        return left.Equals(right);
    }

    private static int ComponentHashCode(object? component)
    {
        if (component is null)
            return 0;

        if (component is string)
            return component.GetHashCode();

        if (component is IEnumerable components)
        {
            unchecked
            {
                var hash = 1;
                foreach (var item in components)
                    hash = hash * 23 + ComponentHashCode(item);
                return hash;
            }
        }

        return component.GetHashCode();
    }

    public static bool operator ==(ValueObject? a, ValueObject? b)
    {
        if (a is null && b is null)
            return true;

        if (a is null || b is null)
            return false;

        return a.Equals(b);
    }

    public static bool operator !=(ValueObject? a, ValueObject? b)
    {
        return !(a == b);
    }
}
#pragma warning restore S4035, S1206
