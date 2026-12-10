using System.Collections.Immutable;

namespace StructuralInspection;

/// <summary>元の左右のスナップショットと差分を保持する比較結果です。</summary>
[System.Diagnostics.DebuggerDisplay("{DebuggerText,nq}")]
public sealed class Comparison
{
    private string DebuggerText => $"Changes = {Changes.Count}";
    internal Comparison(InspectionNode before, InspectionNode after,
        AlignmentNode root, ImmutableArray<Change> changes)
    {
        Before = before;
        After = after;
        Root = root;
        Changes = new(changes);
    }

    /// <summary>変更前のスナップショット。</summary>
    public InspectionNode Before { get; }
    /// <summary>変更後のスナップショット。</summary>
    public InspectionNode After { get; }
    internal AlignmentNode Root { get; }
    /// <summary>比較によって得られた差分。元の比較順序を保持します。</summary>
    public InspectionArray<Change> Changes { get; }
}

internal sealed class AlignmentNode(InspectionNode? before, InspectionNode? after,
    InspectionPath? beforePath, InspectionPath? afterPath, int? beforeIndex, int? afterIndex,
    bool isBoundary, Change? directChange, ImmutableArray<AlignmentNode> children)
{
    internal InspectionNode? Before { get; } = before;
    internal InspectionNode? After { get; } = after;
    internal InspectionPath? BeforePath { get; } = beforePath;
    internal InspectionPath? AfterPath { get; } = afterPath;
    internal int? BeforeIndex { get; } = beforeIndex;
    internal int? AfterIndex { get; } = afterIndex;
    // An incompatible pair is not recursively matched. An added or removed
    // subtree likewise remains intact on its existing side.
    internal bool IsBoundary { get; } = isBoundary;
    internal Change? DirectChange { get; } = directChange;
    internal ImmutableArray<AlignmentNode> Children { get; } = children;
    internal bool HasChanges { get; } = directChange is not null || children.Any(static child => child.HasChanges);
}
