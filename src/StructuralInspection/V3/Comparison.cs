using System.Collections.Immutable;

namespace StructuralInspection;

// Internal candidate; public shape will be determined by Projection and
// Presentation requirements, not by this eager alignment representation.
internal sealed class Comparison(InspectionNode before, InspectionNode after,
    AlignmentNode root, ImmutableArray<Change> changes)
{
    internal InspectionNode Before { get; } = before;
    internal InspectionNode After { get; } = after;
    internal AlignmentNode Root { get; } = root;
    internal ImmutableArray<Change> Changes { get; } = changes;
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
