namespace StructuralInspection;

// Spike #261. Resolve a path from the same catalog, without reopening an input.
// Candidate entry points are internal until the application-level API review.
public sealed partial class FieldCatalog<TSource>
{
    private OriginIndex? origins;

    internal FieldReference? FindField(InspectionPath path, InspectionNode node)
        => FindOrigin(path, node is InspectionNode.Scalar { IsMapKey: true });

    internal FieldReference? FindField(ProjectedNode row) => row.Role switch
    {
        ProjectionRole.Node => FindField(row.Origin.Path, row.Origin.Node),
        ProjectionRole.MapKey => FindOrigin(row.Origin.Path, true),
        _ => null
    };

    internal FieldReference? FindField(Change change) => change switch
    {
        Change.Added added => FindField(added.Path, added.After),
        Change.Removed removed => FindField(removed.Path, removed.Before),
        Change.Modified modified => FindField(modified.Path, modified.After),
        Change.Reordered reordered => FindOrigin(reordered.Path, false),
        _ => null
    };

    private FieldReference? FindOrigin(InspectionPath path, bool mapKey)
    {
        if (path.IsRoot) return null;
        var index = Volatile.Read(ref origins) ?? LazyInitializer.EnsureInitialized(ref origins, BuildOrigins);
        for (var p = path; !p.IsRoot; p = p.Parent!)
        {
            // The occurrence's concrete key and index are irrelevant to the definition.
            // Never call user-provided Equals/GetHashCode, even for typed keys.
            var shape = p.LastSegment switch
            {
                PathSegment.Member member => new Segment(member.Id, null),
                PathSegment.Key key => new Segment(null, key.KeyType),
                PathSegment.Index => default,
                _ => throw new InvalidOperationException()
            };
            if (!index.Parents.TryGetValue(shape, out index)) return null;
        }
        return mapKey ? index.MapKey : index.Value;
    }

    private OriginIndex BuildOrigins()
    {
        // Mounts and explicit IDs invalidate any attempt to recover the ID from a path string.
        var references = Fields.ToDictionary(f => Resolve(f.Reference), f => f.Reference, StringComparer.Ordinal);
        var root = new OriginIndex();
        foreach (var field in Plan.Fields) Add(field.Id, field.Steps);
        foreach (var group in Plan.Groups) Add(group.Id, group.Steps);
        return root;

        void Add(string id, System.Collections.Immutable.ImmutableArray<CatalogPlan<TSource>.Step> steps)
        {
            // Catalog roots and synthetic mount points have no public FieldDefinition.
            if (steps.IsEmpty || !references.TryGetValue(id, out var reference)) return;
            var index = root;
            for (int i = steps.Length - 1; i >= 0; i--)
            {
                var step = steps[i];
                var shape = new Segment(step.Member, step.KeyType);
                if (!index.Parents.TryGetValue(shape, out var parent))
                    index.Parents.Add(shape, parent = new());
                index = parent;
            }
            ref var target = ref (steps[^1].MapKey ? ref index.MapKey : ref index.Value);
            if (target is not null) throw new InvalidOperationException("Ambiguous field origin.");
            target = reference;
        }
    }

    // Process paths leaf-first to walk the parent chain without allocating a path array.
    private readonly record struct Segment(string? Member, Type? KeyType);

    private sealed class OriginIndex
    {
        internal readonly Dictionary<Segment, OriginIndex> Parents = [];
        internal FieldReference? Value;
        internal FieldReference? MapKey;
    }
}
