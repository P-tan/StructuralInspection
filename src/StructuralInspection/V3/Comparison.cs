using System.Collections.Immutable;
using System.Runtime.ExceptionServices;

namespace StructuralInspection;

/// <summary>元の左右の検査結果とメモ化された差分を保持する比較結果です。</summary>
/// <remarks>入力は不変かつ非循環で、未評価の値・比較ポリシーは結果の利用中も安定している必要があります。</remarks>
[System.Diagnostics.DebuggerDisplay("{DebuggerText,nq}")]
public sealed class Comparison
{
    private IEnumerable<Change>? completedChanges;
    private string DebuggerText => Volatile.Read(ref completedChanges) is { } completed
        ? $"Changes = {completed.Count()}" : "Changes = <deferred>";

    internal Comparison(InspectionNode before, InspectionNode after, AlignmentNode root)
    {
        Before = before;
        After = after;
        Root = root;
    }

    /// <summary>変更前の検査結果。</summary>
    public InspectionNode Before { get; }
    /// <summary>変更後の検査結果。</summary>
    public InspectionNode After { get; }
    internal AlignmentNode Root { get; }

    /// <summary>最初の差分まで評価し、変更の有無を取得します。</summary>
    public bool HasChanges => Volatile.Read(ref completedChanges) is { } completed
        ? completed.Any() : Root.HasChanges;

    /// <summary>元の比較順序で差分を遅延列挙します。評価した差分を再利用します。</summary>
    public IEnumerable<Change> Changes => Volatile.Read(ref completedChanges) ?? EnumerateAndCache();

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

    internal sealed record Expansion(bool IsBoundary, Change? DirectChange, IReadOnlyList<AlignmentNode> Children);
    private Expansion? expansion;
    private ExceptionDispatchInfo? failure;
    private bool? hasChanges;

    internal bool IsBoundary => GetExpansion().IsBoundary;
    internal Change? DirectChange => GetExpansion().DirectChange;
    internal IReadOnlyList<AlignmentNode> Children => GetExpansion().Children;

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
                current = SnapshotComparison.Expand(this);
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
        for (int i=0; i<state.Children.Count; i++)
            foreach (var change in state.Children[i].EnumerateChanges())
                yield return change;
        if (state.DirectChange is not null) yield return state.DirectChange;
    }
}
