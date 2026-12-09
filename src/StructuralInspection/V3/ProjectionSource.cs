namespace StructuralInspection;

/// <summary>元の左右の対応関係と差分を参照する読み取り専用情報です。</summary>
// A side-only descendant of a structural change retains the original event
// without inventing an Added/Removed event or an identity correspondence.
public sealed class ProjectionSource
{
    private readonly AlignmentNode? alignment;

    public InspectionNode? Before { get; }
    public InspectionNode? After { get; }
    public InspectionPath? BeforePath { get; }
    public InspectionPath? AfterPath { get; }
    public int? BeforeIndex { get; }
    public int? AfterIndex { get; }
    public Change? DirectChange => alignment?.DirectChange;
    public Change? RelatedChange { get; }
    public bool IsBoundary => alignment?.IsBoundary ?? false;
    public bool HasChanges => alignment?.HasChanges ?? RelatedChange is not null;

    private ProjectionSource(AlignmentNode alignment)
    {
        this.alignment = alignment;
        Before = alignment.Before;
        After = alignment.After;
        BeforePath = alignment.BeforePath;
        AfterPath = alignment.AfterPath;
        BeforeIndex = alignment.BeforeIndex;
        AfterIndex = alignment.AfterIndex;
        RelatedChange = alignment.DirectChange;
    }

    private ProjectionSource(InspectionNode node, InspectionPath path, int? index,
        bool beforeSide, Change? relatedChange)
    {
        if (beforeSide)
        {
            Before = node;
            BeforePath = path;
            BeforeIndex = index;
        }
        else
        {
            After = node;
            AfterPath = path;
            AfterIndex = index;
        }
        RelatedChange = relatedChange;
    }

    internal static ProjectionSource From(Comparison comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        return new(comparison.Root);
    }

    internal static ProjectionSource From(InspectionNode snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.Segment.IsRoot) throw new ArgumentException("Projection requires a root snapshot.", nameof(snapshot));
        return new(snapshot, InspectionPath.Root, null, false, null);
    }

    // Changes-only retains ancestors of actual events. Structural changes
    // expose complete original subtrees in either mode, independently per side.
    // Enumeration reads snapshots only; no new comparisons or domain getters.
    internal IEnumerable<ProjectionSource> EnumerateChildren(bool changesOnly)
    {
        if (alignment is not null)
        {
            if (!alignment.IsBoundary && alignment.DirectChange is not (Change.Added or Change.Removed))
            {
                foreach (var child in alignment.Children)
                    // A reorder belongs to the parent. Even unchanged surviving
                    // children are needed to show the two original orders.
                    if (!changesOnly || child.HasChanges || alignment.DirectChange is Change.Reordered)
                        yield return new(child);
                yield break;
            }
        }

        if (changesOnly && RelatedChange is null) yield break;
        foreach (var child in ExpandSide(Before, BeforePath, true, RelatedChange))
            yield return child;
        foreach (var child in ExpandSide(After, AfterPath, false, RelatedChange))
            yield return child;
    }

    private static IEnumerable<ProjectionSource> ExpandSide(InspectionNode? node,
        InspectionPath? path, bool beforeSide, Change? change)
    {
        if (node is not InspectionNode.Group group)
            yield break;
        bool ordered = group.Kind is GroupKind.Sequence or GroupKind.KeyedSequence;
        for (int i = 0; i < group.Children.Length; i++)
        {
            var child = group.Children[i];
            yield return new(child, path!.Append(child.Segment), ordered ? i : null,
                beforeSide, change);
        }
    }
}
