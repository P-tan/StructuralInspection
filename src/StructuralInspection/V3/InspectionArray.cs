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
    private readonly DeferredInspectionList<T>? deferred;
    internal InspectionArray(ImmutableArray<T> items) => storage = items;
    internal InspectionArray(DeferredInspectionList<T> items) => deferred = items;
    private ImmutableArray<T> Items => storage.IsDefault ? ImmutableArray<T>.Empty : storage;

    internal ImmutableArray<T> Storage => deferred is null ? Items : deferred.ToImmutableArray();
    internal int Length => Count;

    /// <summary>要素数を取得します。</summary>
    public int Count => deferred?.Count ?? (storage.IsDefault ? 0 : storage.Length);
    /// <summary>0から始まる位置にある要素を取得します。</summary>
    /// <param name="index">要素の位置。</param>
    public T this[int index] => deferred is null ? Items[index] : deferred[index];
    /// <summary>格納順に要素を列挙します。</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>検査結果配列の読み取り専用列挙子。内部の格納形式を公開しません。</summary>
    public struct Enumerator
    {
        private readonly InspectionArray<T> items;
        private int next;
        internal Enumerator(InspectionArray<T> items) { this.items=items; next=0; }
        /// <summary>現在の要素を取得します。</summary>
        public T Current => items[next-1];
        /// <summary>次の要素へ進みます。既定値の列挙子は空です。</summary>
        public bool MoveNext()
        {
            if(next>=items.Count) return false;
            next++;
            return true;
        }
    }
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => deferred is null ? ((IEnumerable<T>)Items).GetEnumerator() : deferred.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

    /// <inheritdoc/>
    public bool Equals(InspectionArray<T> other)
    {
        if (deferred is null && other.deferred is null && Items == other.Items ||
            deferred is not null && ReferenceEquals(deferred, other.deferred)) return true;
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
        foreach (var item in this) hash.Add(item);
        return hash.ToHashCode();
    }

    /// <summary>要素の順序と内容が一致するかを判定します。</summary>
    public static bool operator ==(InspectionArray<T> left, InspectionArray<T> right) => left.Equals(right);
    /// <summary>要素の順序または内容が異なるかを判定します。</summary>
    public static bool operator !=(InspectionArray<T> left, InspectionArray<T> right) => !left.Equals(right);
}

// Page allocation is on demand. Cache hits are lock-free;
// first evaluation is serialized per page, not per individual Lazy object.
internal sealed class DeferredInspectionList<T> : IReadOnlyList<T>
{
    // One bit per slot. Only successful values can be read outside the page lock.
    private const int PageSize = sizeof(ulong) * 8;
    private sealed class Page(int length)
    {
        internal readonly T[] Values = new T[length];
        internal ulong Ready;
        internal ulong Evaluating;
        internal System.Runtime.ExceptionServices.ExceptionDispatchInfo?[]? Errors;
    }

    // A single child is common in a restricted tree. Avoid the page table,
    // page and values array for that case. The factory is cleared only after
    // publishing either the value (including null) or the captured exception.
    private sealed class Single
    {
        internal T Value = default!;
        internal System.Runtime.ExceptionServices.ExceptionDispatchInfo? Error;
    }

    private readonly object storage; // Single for count == 1, otherwise Page?[]
    private readonly int count;
    private Func<int,T>? factory;
    private int remaining;

    internal DeferredInspectionList(int count, Func<int,T> factory)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(factory);
        this.count = count;
        storage = count == 1 ? new Single() : new Page?[count / PageSize + (count % PageSize == 0 ? 0 : 1)];
        remaining = count;
        this.factory = count == 0 ? null : factory;
    }

    public int Count => count;
    internal bool HoldsFactory => Volatile.Read(ref factory) is not null;

    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)count) throw new IndexOutOfRangeException();
            if (count == 1) return ReadSingle((Single)storage);
            var pages = (Page?[])storage;
            int pageIndex = index / PageSize;
            int offset = index % PageSize;
            var page = Volatile.Read(ref pages[pageIndex]);
            if (page is null)
            {
                var candidate = new Page(Math.Min(PageSize,count-pageIndex*PageSize));
                page = Interlocked.CompareExchange(ref pages[pageIndex],candidate,null) ?? candidate;
            }
            ulong bit = 1UL << offset;
            if ((Volatile.Read(ref page.Ready) & bit) != 0)
                return page.Values[offset];
            lock (page)
            {
                if ((page.Ready & bit) != 0) return page.Values[offset];
                page.Errors?[offset]?.Throw();
                if ((page.Evaluating & bit) != 0)
                    throw new InvalidOperationException("Reentrant deferred slot evaluation.");
                page.Evaluating |= bit;
                try
                {
                    T value = factory!(index);
                    page.Values[offset] = value;
                    // Nested evaluation can complete other slots on this page.
                    Volatile.Write(ref page.Ready, page.Ready | bit);
                    return value;
                }
                catch (Exception ex)
                {
                    page.Errors ??= new System.Runtime.ExceptionServices.ExceptionDispatchInfo?[page.Values.Length];
                    page.Errors[offset] = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);
                    throw;
                }
                finally
                {
                    page.Evaluating &= ~bit;
                    if (Interlocked.Decrement(ref remaining) == 0)
                        Volatile.Write(ref factory,null);
                }
            }
        }
    }

    private T ReadSingle(Single slot)
    {
        if (Volatile.Read(ref factory) is not null)
        {
            lock (slot)
            {
                if (factory is { } read)
                {
                    if (remaining == 0)
                        throw new InvalidOperationException("Reentrant deferred slot evaluation.");
                    remaining = 0;
                    try
                    {
                        slot.Value = read(0);
                    }
                    catch (Exception error)
                    {
                        slot.Error = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error);
                        throw;
                    }
                    finally
                    {
                        Volatile.Write(ref factory, null);
                    }
                }
            }
        }
        slot.Error?.Throw();
        return slot.Value;
    }

    public IEnumerator<T> GetEnumerator()
    {
        for (int i=0;i<count;i++) yield return this[i];
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
