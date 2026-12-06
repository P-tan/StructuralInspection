using System.Collections;
using System.Collections.Immutable;

namespace ValueCollections;

using System.Diagnostics.CodeAnalysis;

public sealed class ValueDictionary<TKey, TValue> : IValueDictionary<TKey, TValue>,
    IEquatable<ValueDictionary<TKey, TValue>> where TKey : notnull
{
    private readonly ImmutableDictionary<TKey, TValue> items;
    private ValueDictionary(ImmutableDictionary<TKey, TValue> items) => this.items = items;
    public ValueDictionary(IEnumerable<KeyValuePair<TKey, TValue>> items)
        : this(ImmutableDictionary<TKey, TValue>.Empty.AddRange(items)) { }
    public static ValueDictionary<TKey, TValue> Empty { get; } = new(ImmutableDictionary<TKey, TValue>.Empty);
    public int Count => items.Count;
    public IEnumerable<TKey> Keys => items.Keys;
    public IEnumerable<TValue> Values => items.Values;
    public TValue this[TKey key] => items[key];
    public bool ContainsKey(TKey key) => items.ContainsKey(key);
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => items.TryGetValue(key, out value);
    public ValueDictionary<TKey, TValue> Add(TKey key, TValue value) => new(items.Add(key, value));
    public ValueDictionary<TKey, TValue> SetItem(TKey key, TValue value) => new(items.SetItem(key, value));
    public ValueDictionary<TKey, TValue> Remove(TKey key) => new(items.Remove(key));
    public ValueDictionary<TKey, TValue> Clear() => Empty;
    IValueDictionary<TKey, TValue> IValueDictionary<TKey, TValue>.Add(TKey key, TValue value) => Add(key, value);
    IValueDictionary<TKey, TValue> IValueDictionary<TKey, TValue>.SetItem(TKey key, TValue value) => SetItem(key, value);
    IValueDictionary<TKey, TValue> IValueDictionary<TKey, TValue>.Remove(TKey key) => Remove(key);
    IValueDictionary<TKey, TValue> IValueDictionary<TKey, TValue>.Clear() => Clear();
    public bool Equals(ValueDictionary<TKey, TValue>? other) => Equals((IValueDictionary<TKey, TValue>?)other);
    public bool Equals(IValueDictionary<TKey, TValue>? other) => ValueEquality.DictionaryEquals(this, other);
    public override bool Equals(object? obj) => obj is IValueDictionary<TKey, TValue> other && Equals(other);
    public override int GetHashCode() => ValueEquality.DictionaryHash(this);
    public static bool operator ==(ValueDictionary<TKey, TValue>? left, ValueDictionary<TKey, TValue>? right) => object.Equals(left, right);
    public static bool operator !=(ValueDictionary<TKey, TValue>? left, ValueDictionary<TKey, TValue>? right) => !object.Equals(left, right);
    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, TValue>>)items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
