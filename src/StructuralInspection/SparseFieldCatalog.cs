using System.Collections;
using System.Runtime.CompilerServices;

namespace StructuralInspection;

// The list is virtual. Indexing and lookup allocate only the requested
// definition. Enumerating every definition deliberately retains no cache.
internal sealed class CatalogList(int count, Func<int, FieldDefinition> at,
    Func<FieldReference, FieldDefinition?> find, Func<FieldReference?, IEnumerable<FieldDefinition>> children) : IReadOnlyList<FieldDefinition>
{
    public int Count => count;
    public FieldDefinition this[int index] => at(index);
    internal FieldDefinition? Find(FieldReference reference) => find(reference);
    internal IEnumerable<FieldDefinition> Children(FieldReference? parent) => children(parent);
    public IEnumerator<FieldDefinition> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return this[i];
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed partial class FieldCatalog<TSource>
{
    // Reuse the regular catalog operations on just the union of requested paths.
    // Each reduction creates an ordinary immutable catalog, never an input cache.
    private sealed class Sparse(CatalogList list, Func<HashSet<FieldReference>, FieldCatalog<TSource>> reduce)
    {
        internal CatalogList List => list;
        internal Sparse NewOwner() => new(list, reduce);
        internal FieldCatalog<TSource> Reduce(HashSet<FieldReference> paths) => reduce(paths);
        internal readonly object Owner = new();
        private ConditionalWeakTable<InspectionPath, FieldCatalog<TSource>>? origins;
        internal ConditionalWeakTable<InspectionPath, FieldCatalog<TSource>> Origins =>
            LazyInitializer.EnsureInitialized(ref origins, static () => new());
    }

    private readonly Sparse? sparse;

    private FieldCatalog(CatalogId id, Sparse sparse)
    {
        Id = id;
        this.sparse = sparse;
        Fields = sparse.List;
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
        return new(Id, new FieldCatalog<TInput>.Sparse(sparse!.List, paths => Reduce(paths).MapSource(map)));
    }

    private FieldCatalog<TSource> Configure(FieldReference field,
        Func<FieldCatalog<TSource>, FieldCatalog<TSource>> apply)
    {
        var configured = apply(Reduce([field]));
        var replacement = configured.RequireScalar(field);
        FieldDefinition Replace(FieldDefinition f) => f.Reference == field ? replacement : f;
        var list = new CatalogList(Fields.Count, i => Replace(Fields[i]),
            r => r == field ? replacement : sparse!.List.Find(r),
            parent => Children(parent).Select(Replace));
        return new(Id, new Sparse(list, paths => paths.Contains(field) ? apply(Reduce(paths)) : Reduce(paths)));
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
        long count = (long)Fields.Count + extension.Fields.Count;
        if (count > int.MaxValue) throw new NotSupportedException("Catalog exceeds Int32.MaxValue field definitions.");
        var list = new CatalogList((int)count,
            i => i < Fields.Count ? Fields[i] : Under(extension.Fields[i - Fields.Count]), Find, MountedChildren);
        return new(Id, new Sparse(list, Combine));
    }
}
