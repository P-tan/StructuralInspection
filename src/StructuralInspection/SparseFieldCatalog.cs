using System.Runtime.CompilerServices;

namespace StructuralInspection;

// Shared declaration metadata. Selection owners and evaluation state stay private.
internal sealed record CatalogIndex(Func<FieldReference?, bool> ReachesCycle, Func<FieldReference, FieldDefinition?> Find,
    Func<FieldReference?, IEnumerable<FieldDefinition>> Children);

public sealed partial class FieldCatalog<TSource>
{
    // Reuse the regular catalog operations on just the union of requested paths.
    // Each reduction creates an ordinary immutable catalog, never an input cache.
    private sealed class Sparse(CatalogIndex index, Func<HashSet<FieldReference>, FieldCatalog<TSource>> reduce)
    {
        internal CatalogIndex Index => index;
        internal Sparse NewOwner() => new(index, reduce);
        internal FieldCatalog<TSource> Reduce(HashSet<FieldReference> paths) => reduce(paths);
        internal readonly object Owner = new();
        private ConditionalWeakTable<InspectionPath, FieldCatalog<TSource>>? origins;
        internal ConditionalWeakTable<InspectionPath, FieldCatalog<TSource>> Origins =>
            LazyInitializer.EnsureInitialized(ref origins, static () => new());
    }

    private readonly Sparse? sparse;
    internal bool SharesDefinitionsWith(FieldCatalog<TSource> other) => sparse is null
        ? ReferenceEquals(index, other.index) : ReferenceEquals(sparse.Index, other.sparse?.Index);

    private FieldCatalog(CatalogId id, Sparse sparse)
    {
        Id = id;
        this.sparse = sparse;
    }

    private FieldCatalog<TSource> Reduce(HashSet<FieldReference> paths) => sparse?.Reduce(paths) ?? this;

    private FieldCatalog<TSource> ForSelection(HashSet<FieldReference> paths)
    {
        var subset = Reduce(paths);
        // Results can outlive the prepared selection. Retain its origin index
        // only as long as the private root marker is reachable.
        subset.Plan.SetSelectionOwner(sparse!.Owner);
        sparse.Origins.Add(subset.Plan.SelectionRoot.Path, subset);
        return subset;
    }

    private FieldCatalog<TSource> ForSelection(FieldSelection[] selections)
    {
        ArgumentNullException.ThrowIfNull(selections);
        var paths = new HashSet<FieldReference>();
        foreach (var selection in selections)
        {
            ArgumentNullException.ThrowIfNull(selection);
            paths.Add(selection.Reference);
            foreach (var selector in selection.ElementSelectors)
                if (selector.ConditionField is { } field) paths.Add(field);
        }
        return ForSelection(paths);
    }

    private FieldCatalog<TSource> ForRestore(FieldSelectionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var paths = new HashSet<FieldReference>();
        foreach (var saved in snapshot.Selections)
            if (saved?.Reference is { } field) paths.Add(field);
        return ForSelection(paths);
    }

    private FieldCatalog<TInput> MapSparse<TInput>(Func<TInput, TSource> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return new(Id, new FieldCatalog<TInput>.Sparse(sparse!.Index, paths => Reduce(paths).MapSource(map)));
    }

    private FieldCatalog<TSource> Configure(FieldReference field,
        Func<FieldCatalog<TSource>, FieldCatalog<TSource>> apply)
    {
        var configured = apply(Reduce([field]));
        var replacement = configured.RequireScalar(field);
        FieldDefinition Replace(FieldDefinition f) => f.Reference == field ? replacement : f;
        var configuredIndex = new CatalogIndex(sparse!.Index.ReachesCycle,
            r => r == field ? replacement : sparse!.Index.Find(r),
            parent => Children(parent).Select(Replace));
        return new(Id, new Sparse(configuredIndex, paths => paths.Contains(field) ? apply(Reduce(paths)) : Reduce(paths)));
    }

    private FieldCatalog<TSource> ExtendSparse<TInput, TView>(FieldReference? scope,
        FieldCatalog<TView> extension, Func<TInput, TView> map,
        Func<FieldCatalog<TSource>, FieldCatalog<TView>, Func<TInput, TView>, FieldCatalog<TSource>> mount)
    {
        FieldCatalog<TSource> Combine(HashSet<FieldReference> paths)
        {
            if (scope is not null) paths.Add(scope);
            return mount(Reduce(paths), extension.Reduce(paths), map);
        }
        // Check namespaces, placement and element constraints at construction.
        _ = Combine([]);
        var parent = scope is null ? null : Reduce([scope]).Fields.Single(f =>
            f.Parent == scope && f.Kind == FieldKind.Group).Reference;
        FieldDefinition Under(FieldDefinition f) => parent is null ? f : f.Under(parent);
        FieldDefinition? Find(FieldReference reference)
        {
            if (TryGetField(reference, out var field)) return field;
            return extension.TryGetField(reference, out field) ? Under(field) : null;
        }
        IEnumerable<FieldDefinition> MountedChildren(FieldReference? group)
        {
            var current = Children(group);
            if (group == parent) return current.Concat(extension.Children(null).Select(Under));
            return group is null ? current : current.Concat(extension.Children(group));
        }
        // Only the mounting path acquires the recursive extension. A sibling
        // of the same CLR type is still finite. Never parse a pinned ID.
        var recursive = IsRecursive || extension.IsRecursive;
        HashSet<FieldReference>? ancestors = null;
        if (extension.IsRecursive && parent is not null)
        {
            ancestors = [parent];
            foreach (var ancestor in GetAncestors(parent)) ancestors.Add(ancestor.Reference);
        }
        bool MountedRecursion(FieldReference? start) => recursive && (start is null ||
            ancestors?.Contains(start) == true || ReachesCycle(start) || extension.ReachesCycle(start));
        var combined = new CatalogIndex(MountedRecursion, Find, MountedChildren);
        return new(Id, new Sparse(combined, Combine));
    }
}
