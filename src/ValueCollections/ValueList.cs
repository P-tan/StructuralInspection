using System.Collections;
using System.Collections.Immutable;

namespace ValueCollections;

public sealed class ValueList<T> : IValueList<T>, IEquatable<ValueList<T>>
{
    private readonly ImmutableList<T> items;
    private ValueList(ImmutableList<T> items) => this.items = items;
    public ValueList(IEnumerable<T> items) : this(items.ToImmutableList()) { }
    public static ValueList<T> Empty { get; } = new(ImmutableList<T>.Empty);
    public int Count => items.Count;
    public T this[int index] => items[index];

    public ValueList<T> Add(T item) => new(items.Add(item));
    IValueList<T> IValueList<T>.Add(T item) => Add(item);
    public ValueList<T> Insert(int index, T item) => new(items.Insert(index, item));
    IValueList<T> IValueList<T>.Insert(int index, T item) => Insert(index, item);
    public ValueList<T> SetItem(int index, T item) => new(items.SetItem(index, item));
    IValueList<T> IValueList<T>.SetItem(int index, T item) => SetItem(index, item);
    public ValueList<T> RemoveAt(int index) => new(items.RemoveAt(index));
    IValueList<T> IValueList<T>.RemoveAt(int index) => RemoveAt(index);
    public ValueList<T> Clear() => Empty;
    IValueList<T> IValueList<T>.Clear() => Clear();

    public bool Equals(ValueList<T>? other) => Equals((IValueList<T>?)other);
    public bool Equals(IValueList<T>? other) => ValueEquality.OrderedEquals(this, other);
    public override bool Equals(object? obj) => obj is IValueList<T> other && Equals(other);
    public override int GetHashCode() => ValueEquality.OrderedHash(this);
    public static bool operator ==(ValueList<T>? left, ValueList<T>? right) => object.Equals(left, right);
    public static bool operator !=(ValueList<T>? left, ValueList<T>? right) => !object.Equals(left, right);
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
