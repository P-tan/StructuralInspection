using System.Collections;
using System.Collections.Immutable;

namespace ValueCollections;

public sealed class ValueSet<T> : IValueSet<T>, IEquatable<ValueSet<T>>
{
    private readonly ImmutableHashSet<T> items;
    private ValueSet(ImmutableHashSet<T> items) => this.items = items;
    public ValueSet(IEnumerable<T> items) : this(ImmutableHashSet<T>.Empty.Union(items)) { }
    public static ValueSet<T> Empty { get; } = new(ImmutableHashSet<T>.Empty);
    public int Count => items.Count;
    public bool Contains(T item) => items.Contains(item);
    public bool IsProperSubsetOf(IEnumerable<T> other) => items.IsProperSubsetOf(other);
    public bool IsProperSupersetOf(IEnumerable<T> other) => items.IsProperSupersetOf(other);
    public bool IsSubsetOf(IEnumerable<T> other) => items.IsSubsetOf(other);
    public bool IsSupersetOf(IEnumerable<T> other) => items.IsSupersetOf(other);
    public bool Overlaps(IEnumerable<T> other) => items.Overlaps(other);
    public bool SetEquals(IEnumerable<T> other) => items.SetEquals(other);
    public ValueSet<T> Add(T item) => new(this.items.Add(item));
    IValueSet<T> IValueSet<T>.Add(T item) => Add(item);
    public ValueSet<T> Remove(T item) => new(this.items.Remove(item));
    IValueSet<T> IValueSet<T>.Remove(T item) => Remove(item);
    public ValueSet<T> Union(IEnumerable<T> items) => new(this.items.Union(items));
    IValueSet<T> IValueSet<T>.Union(IEnumerable<T> items) => Union(items);
    public ValueSet<T> Intersect(IEnumerable<T> items) => new(this.items.Intersect(items));
    IValueSet<T> IValueSet<T>.Intersect(IEnumerable<T> items) => Intersect(items);
    public ValueSet<T> Except(IEnumerable<T> items) => new(this.items.Except(items));
    IValueSet<T> IValueSet<T>.Except(IEnumerable<T> items) => Except(items);
    public ValueSet<T> SymmetricExcept(IEnumerable<T> items) => new(this.items.SymmetricExcept(items));
    IValueSet<T> IValueSet<T>.SymmetricExcept(IEnumerable<T> items) => SymmetricExcept(items);
    public ValueSet<T> Clear() => Empty;
    IValueSet<T> IValueSet<T>.Clear() => Clear();
    public bool Equals(ValueSet<T>? other) => Equals((IValueSet<T>?)other);
    public bool Equals(IValueSet<T>? other) => ValueEquality.SetEquals(this, other);
    public override bool Equals(object? obj) => obj is IValueSet<T> other && Equals(other);
    public override int GetHashCode() => ValueEquality.SetHash(this);
    public static bool operator ==(ValueSet<T>? left, ValueSet<T>? right) => object.Equals(left, right);
    public static bool operator !=(ValueSet<T>? left, ValueSet<T>? right) => !object.Equals(left, right);
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
