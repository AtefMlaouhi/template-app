namespace Egma.Technical.Domain.Core;

#pragma warning disable S4035
public abstract class TypedIdValueBase(Guid value) : IEquatable<TypedIdValueBase>
{
    public Guid Value { get; } = value;

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(null, obj)) return false;
        return obj is TypedIdValueBase other && Equals(other);
    }

    public bool Equals(TypedIdValueBase? other)
    {
        if (ReferenceEquals(null, other)) return false;
        return this.Value == other.Value;
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }

    public static bool operator ==(TypedIdValueBase? obj1, TypedIdValueBase? obj2)
    {
        if (ReferenceEquals(obj1, null))
        {
            return ReferenceEquals(obj2, null);
        }
        return obj1.Equals(obj2);
    }

    public static bool operator !=(TypedIdValueBase? x, TypedIdValueBase? y)
    {
        return !(x == y);
    }
}
#pragma warning restore S4035
