using System.Collections;
using System.Collections.Immutable;

namespace StructuralInspection.V3;

// Candidate public storage contract. Keep internal until the API review.
// Wrap owned immutable storage without copying or exposing mutable buffers.
internal readonly struct ResultArray<T> : IEquatable<ResultArray<T>>, IReadOnlyList<T>
{
    private readonly ImmutableArray<T> storage;
    internal ResultArray(ImmutableArray<T> items) => storage = items;
    private ImmutableArray<T> Items => storage.IsDefault ? ImmutableArray<T>.Empty : storage;

    internal ImmutableArray<T> Storage => Items;
    internal int Length => Count;

    public int Count => storage.IsDefault ? 0 : storage.Length;
    public T this[int index] => Items[index];
    public ImmutableArray<T>.Enumerator GetEnumerator() => Items.GetEnumerator();
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

    public bool Equals(ResultArray<T> other)
    {
        if (Items == other.Items) return true;
        if (Count != other.Count) return false;
        var comparer = EqualityComparer<T>.Default;
        for (int i = 0; i < Count; i++)
            if (!comparer.Equals(this[i], other[i])) return false;
        return true;
    }

    public override bool Equals(object? obj) => obj is ResultArray<T> other && Equals(other);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Count);
        foreach (var item in Items) hash.Add(item);
        return hash.ToHashCode();
    }

    public static bool operator ==(ResultArray<T> left, ResultArray<T> right) => left.Equals(right);
    public static bool operator !=(ResultArray<T> left, ResultArray<T> right) => !left.Equals(right);
}
