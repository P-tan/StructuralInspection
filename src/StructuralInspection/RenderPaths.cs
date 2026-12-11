namespace StructuralInspection;

// Resolve each visible segment once on its own side, including synthetic
// MapEntry children whose origin points to the same physical map value.
internal sealed class RenderPaths(ProjectedNode? root, PresentationContext context,
    PresentationConfiguration? configuration, RenderLabelSet labels, PathFormatConfiguration format)
{
    private readonly RenderPathIndex index = new(root);
    private readonly Dictionary<ProjectedNode, string> names = new(ReferenceEqualityComparer.Instance);

    internal RenderPathIndex.Entry this[ProjectedNode node] => index[node];

    private string Name(ProjectedNode row)
    {
        if (names.TryGetValue(row, out var name)) return name;
        name = row.Role switch
        {
            ProjectionRole.MapEntry => row.Index!.Value.ToString(context.Culture),
            ProjectionRole.MapKey => labels.Key,
            _ when index[row].Parent?.Row.Role == ProjectionRole.MapEntry => labels.Value,
            _ when row.Origin.Node.Segment is PathSegment.Key or PathSegment.Index =>
                row.GetDisplayKey(context, configuration) ?? row.GetDisplayName(context, configuration),
            _ => row.GetDisplayName(context, configuration)
        };
        name = format.SegmentPrefix + name + format.SegmentSuffix;
        names.Add(row, name);
        return name;
    }

    internal string Path(RenderPathIndex.Entry entry, int skip = 0)
    {
        if (entry.Depth == 0) return labels.Root;
        if (skip >= entry.Depth - 1) return Name(entry.Row);
        return string.Join(format.Separator, entry.Segments().Skip(skip).Select(Name));
    }

    internal static RenderPathIndex.Entry Group(RenderPathIndex.Entry entry, int depth)
    {
        var group = entry;
        if (group.Row.Role != ProjectionRole.MapEntry &&
            (group.Row.Role == ProjectionRole.MapKey || group.Row.Origin.Node is InspectionNode.Scalar))
            group = group.Parent ?? group;
        while (group.Depth > depth) group = group.Parent!;
        return group;
    }
}
