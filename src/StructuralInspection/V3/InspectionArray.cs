using System.Collections;
using System.Collections.Immutable;

namespace StructuralInspection;

/// <summary>要素の順序と内容で比較する、読み取り専用の検査結果配列です。</summary>
/// <typeparam name="T">要素の型。</typeparam>
/// <remarks>既定値は空配列と等価です。要素は EqualityComparer&lt;T&gt;.Default で比較します。</remarks>
[System.Diagnostics.DebuggerDisplay("Count = {Count}")]
public readonly struct InspectionArray<T> : IEquatable<InspectionArray<T>>, IReadOnlyList<T>
{
    private readonly ImmutableArray<T> storage;
    internal InspectionArray(ImmutableArray<T> items) => storage = items;
    private ImmutableArray<T> Items => storage.IsDefault ? ImmutableArray<T>.Empty : storage;

    internal ImmutableArray<T> Storage => Items;
    internal int Length => Count;

    /// <summary>要素数を取得します。</summary>
    public int Count => storage.IsDefault ? 0 : storage.Length;
    /// <summary>0から始まる位置にある要素を取得します。</summary>
    /// <param name="index">要素の位置。</param>
    public T this[int index] => Items[index];
    /// <summary>格納順に要素を列挙します。</summary>
    public Enumerator GetEnumerator() => new(Items);

    /// <summary>検査結果配列の読み取り専用列挙子。内部の格納形式を公開しません。</summary>
    public struct Enumerator
    {
        private readonly ImmutableArray<T> items;
        private int next;
        internal Enumerator(ImmutableArray<T> items) { this.items=items; next=0; }
        /// <summary>現在の要素を取得します。</summary>
        public T Current => items[next-1];
        /// <summary>次の要素へ進みます。既定値の列挙子は空です。</summary>
        public bool MoveNext()
        {
            if(items.IsDefault || next>=items.Length) return false;
            next++;
            return true;
        }
    }
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

    /// <inheritdoc/>
    public bool Equals(InspectionArray<T> other)
    {
        if (Items == other.Items) return true;
        if (Count != other.Count) return false;
        var comparer = EqualityComparer<T>.Default;
        for (int i = 0; i < Count; i++)
            if (!comparer.Equals(this[i], other[i])) return false;
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is InspectionArray<T> other && Equals(other);
    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Count);
        foreach (var item in Items) hash.Add(item);
        return hash.ToHashCode();
    }

    /// <summary>要素の順序と内容が一致するかを判定します。</summary>
    public static bool operator ==(InspectionArray<T> left, InspectionArray<T> right) => left.Equals(right);
    /// <summary>要素の順序または内容が異なるかを判定します。</summary>
    public static bool operator !=(InspectionArray<T> left, InspectionArray<T> right) => !left.Equals(right);
}
