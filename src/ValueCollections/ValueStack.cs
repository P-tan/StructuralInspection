using System.Collections;
using System.Collections.Immutable;

namespace ValueCollections;

public sealed class ValueStack<T> : IValueStack<T>, IEquatable<ValueStack<T>>
{
    private readonly ImmutableStack<T> items;
    private ValueStack(ImmutableStack<T> items, int count) { this.items = items; Count = count; }
    /// <summary>Input is enumerated in top-to-bottom order.</summary>
    public ValueStack(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var current = ImmutableStack<T>.Empty;
        int count = 0;
        foreach (var item in items.Reverse()) { current = current.Push(item); count++; }
        this.items = current;
        Count = count;
    }
    public static ValueStack<T> Empty { get; } = new(ImmutableStack<T>.Empty, 0);
    public int Count { get; }
    public bool IsEmpty => Count == 0;
    public T Peek() => items.Peek();
    public ValueStack<T> Push(T item) => new(items.Push(item), checked(Count + 1));
    public ValueStack<T> Pop() => new(items.Pop(), Count - 1);
    public ValueStack<T> Clear() => Empty;
    IValueStack<T> IValueStack<T>.Push(T item) => Push(item);
    IValueStack<T> IValueStack<T>.Pop() => Pop();
    IValueStack<T> IValueStack<T>.Clear() => Clear();

    public bool Equals(ValueStack<T>? other) => Equals((IValueStack<T>?)other);
    public bool Equals(IValueStack<T>? other) => ValueEquality.OrderedEquals(this, other);
    public override bool Equals(object? obj) => obj is IValueStack<T> other && Equals(other);
    public override int GetHashCode() => ValueEquality.OrderedHash(this);
    public static bool operator ==(ValueStack<T>? left, ValueStack<T>? right) => object.Equals(left, right);
    public static bool operator !=(ValueStack<T>? left, ValueStack<T>? right) => !object.Equals(left, right);
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
