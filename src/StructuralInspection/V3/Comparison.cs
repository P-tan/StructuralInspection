using System.Collections.Immutable;
using System.Runtime.ExceptionServices;

namespace StructuralInspection;

/// <summary>元の左右の検査結果とメモ化された差分を保持する比較結果です。</summary>
/// <remarks>入力は不変かつ非循環で、未評価の値・比較ポリシーは結果の利用中も安定している必要があります。</remarks>
[System.Diagnostics.DebuggerDisplay("{DebuggerText,nq}")]
public sealed class Comparison
{
    private IEnumerable<Change>? completedChanges;
    private readonly Lazy<InspectionNode> before;
    private readonly Lazy<InspectionNode> after;
    private readonly Lazy<AlignmentNode> root;
    private readonly bool shared;
    private string DebuggerText => Volatile.Read(ref completedChanges) is { } completed
        ? $"Changes = {completed.Count()}" : "Changes = <deferred>";

    internal Comparison(Func<InspectionNode> inspectBefore, Func<InspectionNode> inspectAfter, bool shared)
    {
        this.shared = shared;
        before = new(inspectBefore);
        after = shared ? before : new(inspectAfter);
        root = new(() =>
        {
            var left = Before;
            var right = After;
            // A comparison of unrelated snapshots has no single catalog.
            if (left.Segment is PathSegment.Root a && right.Segment is PathSegment.Root b &&
                (ReferenceEquals(a, b) || a.Owner is not null && ReferenceEquals(a.Owner, b.Owner)))
                return new AlignmentNode(left, right, a.Path, b.Path, null, null);
            return new AlignmentNode(left, right, InspectionPath.Root, InspectionPath.Root, null, null);
        });
    }

    /// <summary>変更前の検査結果。必要時にルートを評価します。</summary>
    public InspectionNode Before => before.Value;
    /// <summary>変更後の検査結果。必要時にルートを評価します。</summary>
    public InspectionNode After => after.Value;
    internal AlignmentNode Root => root.Value;

    /// <summary>最初の差分まで評価し、変更の有無を取得します。</summary>
    public bool HasChanges => !shared && (Volatile.Read(ref completedChanges) is { } completed
        ? completed.Any() : Root.HasChanges);

    /// <summary>元の比較順序で差分を遅延列挙します。評価した差分を再利用します。</summary>
    public IEnumerable<Change> Changes => shared ? ImmutableArray<Change>.Empty
        : Volatile.Read(ref completedChanges) ?? EnumerateAndCache();

    private IEnumerable<Change> EnumerateAndCache()
    {
        if (Volatile.Read(ref completedChanges) is { } completed)
        {
            foreach (var change in completed) yield return change;
            yield break;
        }
        ImmutableArray<Change>.Builder? collected = null;
        foreach (var change in Root.EnumerateChanges())
        {
            yield return change;
            // Partial enumeration does not retain a suspended source or a
            // buffer on the comparison itself.
            (collected ??= ImmutableArray.CreateBuilder<Change>()).Add(change);
        }
        IEnumerable<Change> result = collected is null ? ImmutableArray<Change>.Empty
            : collected.Count == collected.Capacity ? collected.MoveToImmutable() : collected.ToImmutable();
        Interlocked.CompareExchange(ref completedChanges, result, null);
    }
}

internal sealed class AlignmentNode(InspectionNode? before, InspectionNode? after,
    InspectionPath? beforePath, InspectionPath? afterPath, int? beforeIndex, int? afterIndex)
{
    internal InspectionNode? Before { get; } = before;
    internal InspectionNode? After { get; } = after;
    internal InspectionPath? BeforePath { get; } = beforePath;
    internal InspectionPath? AfterPath { get; } = afterPath;
    internal int? BeforeIndex { get; } = beforeIndex;
    internal int? AfterIndex { get; } = afterIndex;

    internal sealed record Expansion(bool IsBoundary, Change? DirectChange, IReadOnlyList<AlignmentNode> Children,
        ITypedRowComparison? TypedRows = null);

    // Installed only while constructing an unpublished alignment slot.
    internal ITypedRowComparison? RowComparison { get; private set; }
    internal int RowIndex { get; private set; }
    internal void BindRow(ITypedRowComparison comparison,int index)
    {
        RowComparison=comparison;
        RowIndex=index;
    }
    internal void BindScalarChange(Change? change)
        => expansion=new(false,change,[]);
    private Expansion? expansion;
    private ExceptionDispatchInfo? failure;
    private bool? hasChanges;

    internal bool IsBoundary => GetExpansion().IsBoundary;
    internal Change? DirectChange => GetExpansion().DirectChange;
    internal IReadOnlyList<AlignmentNode> Children => GetExpansion().Children;

    // Probe the same memoized slots as EnumerateChanges before allocating
    // a row, its paths and its member alignments for a filtered projection.
    internal bool ChildHasChanges(int index)
    {
        if (ReferenceEquals(Before, After)) return false;
        if (RowComparison is { } row)
            return row.GetChange(RowIndex, index) is not null;

        var state = GetExpansion();
        if (state.TypedRows is not { } typed || !typed.SupportsRow(index))
            return state.Children[index].HasChanges;
        for (int member = 0; member < typed.MemberCount; member++)
            if (typed.GetChange(index, member) is not null) return true;
        return false;
    }

    internal bool HasChanges
    {
        get
        {
            lock (this)
                return hasChanges ??= EnumerateChanges().Any();
        }
    }

    private Expansion GetExpansion()
    {
        var current = Volatile.Read(ref expansion);
        if (current is not null) return current;
        Volatile.Read(ref failure)?.Throw();
        lock (this)
        {
            current = expansion;
            if (current is not null) return current;
            failure?.Throw();
            try
            {
                current = InspectionComparison.Expand(this);
                Volatile.Write(ref expansion, current);
                return current;
            }
            catch (Exception ex)
            {
                Volatile.Write(ref failure, ExceptionDispatchInfo.Capture(ex));
                throw;
            }
        }
    }

    internal IEnumerable<Change> EnumerateChanges()
    {
        // A shared inspection has no changes; projection may still expand
        // its children when a full view is explicitly requested.
        if (Before is not null && ReferenceEquals(Before, After)) yield break;
        var state = GetExpansion();
        int start=0;
        if(state.TypedRows is IScalarRangeComparison range)
        {
            foreach(var change in range.EnumerateMatchedChanges())yield return change;
            start=range.MatchedCount;
        }
        for (int i=start; i<state.Children.Count; i++)
        {
            if(state.TypedRows is {} typed && typed.SupportsRow(i))
            {
                for(int member=0;member<typed.MemberCount;member++)
                    if(typed.GetChange(i,member) is {} change) yield return change;
            }
            else
                foreach (var change in state.Children[i].EnumerateChanges())
                    yield return change;
        }
        if (state.DirectChange is not null) yield return state.DirectChange;
    }
}
