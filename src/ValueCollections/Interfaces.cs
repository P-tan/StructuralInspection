namespace ValueCollections;

/// <summary>
/// Marker for a persistent immutable collection with content-based equality.
/// Elements and keys must have stable equality and hash codes.
/// </summary>
public interface IValueCollection<T> : IReadOnlyCollection<T>;

/// <summary>Ordered sequence equality across list and array implementations.</summary>
public interface IValueList<T> : IValueCollection<T>, IReadOnlyList<T>, IEquatable<IValueList<T>>
{
    IValueList<T> Add(T item);
    IValueList<T> Insert(int index, T item);
    IValueList<T> SetItem(int index, T item);
    IValueList<T> RemoveAt(int index);
    IValueList<T> Clear();
}

/// <summary>Array-backed list; uses the same equality domain as IValueList.</summary>
public interface IValueArray<T> : IValueList<T>;

/// <summary>Stack equality in top-to-bottom order.</summary>
public interface IValueStack<T> : IValueCollection<T>, IEquatable<IValueStack<T>>
{
    bool IsEmpty { get; }
    T Peek();
    IValueStack<T> Push(T item);
    IValueStack<T> Pop();
    IValueStack<T> Clear();
}

/// <summary>Queue equality in dequeue order.</summary>
public interface IValueQueue<T> : IValueCollection<T>, IEquatable<IValueQueue<T>>
{
    bool IsEmpty { get; }
    T Peek();
    IValueQueue<T> Enqueue(T item);
    IValueQueue<T> Dequeue();
    IValueQueue<T> Clear();
}

/// <summary>Unordered equality using EqualityComparer&lt;T&gt;.Default.</summary>
public interface IValueSet<T> : IValueCollection<T>, IReadOnlySet<T>, IEquatable<IValueSet<T>>
{
    IValueSet<T> Add(T item);
    IValueSet<T> Remove(T item);
    IValueSet<T> Union(IEnumerable<T> items);
    IValueSet<T> Intersect(IEnumerable<T> items);
    IValueSet<T> Except(IEnumerable<T> items);
    IValueSet<T> SymmetricExcept(IEnumerable<T> items);
    IValueSet<T> Clear();
}

/// <summary>Unordered key/value equality using default key and value comparers.</summary>
public interface IValueDictionary<TKey, TValue> : IValueCollection<KeyValuePair<TKey, TValue>>,
    IReadOnlyDictionary<TKey, TValue>, IEquatable<IValueDictionary<TKey, TValue>> where TKey : notnull
{
    IValueDictionary<TKey, TValue> Add(TKey key, TValue value);
    IValueDictionary<TKey, TValue> SetItem(TKey key, TValue value);
    IValueDictionary<TKey, TValue> Remove(TKey key);
    IValueDictionary<TKey, TValue> Clear();
}
