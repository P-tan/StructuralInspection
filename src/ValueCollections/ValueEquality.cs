namespace ValueCollections;

/// <summary>Shared equality and hash algorithms for implementations of the value collection contracts.</summary>
public static class ValueEquality
{
    public static bool OrderedEquals<T>(IReadOnlyCollection<T> left, IReadOnlyCollection<T>? right)
        => ReferenceEquals(left, right) || right is not null && left.Count == right.Count &&
            left.SequenceEqual(right, EqualityComparer<T>.Default);

    public static int OrderedHash<T>(IReadOnlyCollection<T> items)
    {
        var hash = new HashCode();
        hash.Add(items.Count);
        foreach (var item in items) hash.Add(item, EqualityComparer<T>.Default);
        return hash.ToHashCode();
    }

    public static bool SetEquals<T>(IValueSet<T> left, IValueSet<T>? right)
        => ReferenceEquals(left, right) || right is not null && left.Count == right.Count &&
            left.All(right.Contains);

    public static int SetHash<T>(IValueSet<T> items)
    {
        int sum = 0, xor = 0;
        foreach (var item in items)
        {
            int hash = item is null ? 0 : EqualityComparer<T>.Default.GetHashCode(item);
            sum = unchecked(sum + hash);
            xor ^= hash;
        }
        return HashCode.Combine(items.Count, sum, xor);
    }

    public static bool DictionaryEquals<TKey, TValue>(IValueDictionary<TKey, TValue> left,
        IValueDictionary<TKey, TValue>? right) where TKey : notnull
    {
        if (ReferenceEquals(left, right)) return true;
        if (right is null || left.Count != right.Count) return false;
        foreach (var (key, value) in left)
            if (!right.TryGetValue(key, out var other) || !EqualityComparer<TValue>.Default.Equals(value, other))
                return false;
        return true;
    }

    public static int DictionaryHash<TKey, TValue>(IValueDictionary<TKey, TValue> items) where TKey : notnull
    {
        int sum = 0, xor = 0;
        foreach (var (key, value) in items)
        {
            int hash = HashCode.Combine(key, value);
            sum = unchecked(sum + hash);
            xor ^= hash;
        }
        return HashCode.Combine(items.Count, sum, xor);
    }
}
