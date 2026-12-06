using System.Collections;
using System.Collections.Immutable;

namespace ValueCollections;

public sealed class ValueArray<T> : IValueArray<T>, IEquatable<ValueArray<T>>
{
    private readonly ImmutableArray<T> items;
    private ValueArray(ImmutableArray<T> items) => this.items = items;
    public ValueArray(IEnumerable<T> items) : this(items.ToImmutableArray()) { }
    public static ValueArray<T> Empty { get; } = new(ImmutableArray<T>.Empty);
    public int Count => items.Length;
    public T this[int index] => items[index];

    public ValueArray<T> Add(T item) => new(items.Add(item));
    IValueList<T> IValueList<T>.Add(T item) => Add(item);
    public ValueArray<T> Insert(int index, T item) => new(items.Insert(index, item));
    IValueList<T> IValueList<T>.Insert(int index, T item) => Insert(index, item);
    public ValueArray<T> SetItem(int index, T item) => new(items.SetItem(index, item));
    IValueList<T> IValueList<T>.SetItem(int index, T item) => SetItem(index, item);
    public ValueArray<T> RemoveAt(int index) => new(items.RemoveAt(index));
    IValueList<T> IValueList<T>.RemoveAt(int index) => RemoveAt(index);
    public ValueArray<T> Clear() => Empty;
    IValueList<T> IValueList<T>.Clear() => Clear();

    public bool Equals(ValueArray<T>? other) => Equals((IValueList<T>?)other);
    public bool Equals(IValueList<T>? other) => ValueEquality.OrderedEquals(this, other);
    public override bool Equals(object? obj) => obj is IValueList<T> other && Equals(other);
    public override int GetHashCode() => ValueEquality.OrderedHash(this);
    public static bool operator ==(ValueArray<T>? left, ValueArray<T>? right) => object.Equals(left, right);
    public static bool operator !=(ValueArray<T>? left, ValueArray<T>? right) => !object.Equals(left, right);
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
