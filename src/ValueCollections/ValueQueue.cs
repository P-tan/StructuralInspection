using System.Collections;
using System.Collections.Immutable;

namespace ValueCollections;

public sealed class ValueQueue<T> : IValueQueue<T>, IEquatable<ValueQueue<T>>
{
    private readonly ImmutableQueue<T> items;
    private ValueQueue(ImmutableQueue<T> items, int count) { this.items = items; Count = count; }
    /// <summary>Input is enumerated in dequeue order.</summary>
    public ValueQueue(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var current = ImmutableQueue<T>.Empty;
        int count = 0;
        foreach (var item in items) { current = current.Enqueue(item); count++; }
        this.items = current;
        Count = count;
    }
    public static ValueQueue<T> Empty { get; } = new(ImmutableQueue<T>.Empty, 0);
    public int Count { get; }
    public bool IsEmpty => Count == 0;
    public T Peek() => items.Peek();
    public ValueQueue<T> Enqueue(T item) => new(items.Enqueue(item), checked(Count + 1));
    public ValueQueue<T> Dequeue() => new(items.Dequeue(), Count - 1);
    public ValueQueue<T> Clear() => Empty;
    IValueQueue<T> IValueQueue<T>.Enqueue(T item) => Enqueue(item);
    IValueQueue<T> IValueQueue<T>.Dequeue() => Dequeue();
    IValueQueue<T> IValueQueue<T>.Clear() => Clear();

    public bool Equals(ValueQueue<T>? other) => Equals((IValueQueue<T>?)other);
    public bool Equals(IValueQueue<T>? other) => ValueEquality.OrderedEquals(this, other);
    public override bool Equals(object? obj) => obj is IValueQueue<T> other && Equals(other);
    public override int GetHashCode() => ValueEquality.OrderedHash(this);
    public static bool operator ==(ValueQueue<T>? left, ValueQueue<T>? right) => object.Equals(left, right);
    public static bool operator !=(ValueQueue<T>? left, ValueQueue<T>? right) => !object.Equals(left, right);
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
