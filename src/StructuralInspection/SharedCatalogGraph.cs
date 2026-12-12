using static StructuralInspection.FieldPathEncoding;

namespace StructuralInspection;

// One node per bound shape resolver, not per CLR type or absolute path. Only
// edges carry member identity; each occurrence gets its own path and parent.
internal sealed class SharedCatalogGraph
{
    private sealed record Edge(string Segment, CatalogMember? Member, Node Child);
    private sealed class Node(CatalogShape shape, Edge[] children, long size, bool hasPinnedId)
    {
        internal CatalogShape Shape => shape;
        internal Edge[] Children => children;
        internal long Size => size;
        internal bool HasPinnedId => hasPinnedId;

        // Avoid scanning a wide group once per field during full enumeration.
        private readonly Dictionary<string, Edge>? byName = children.Length > 8
            ? children.ToDictionary(e => e.Segment, StringComparer.Ordinal) : null;
        private readonly long[]? ends = children.Length > 8 ? Ends(children) : null;

        private static long[] Ends(Edge[] edges)
        {
            long sum = 0;
            return edges.Select(e => sum += e.Child.Size).ToArray();
        }

        internal Edge? Find(string part)
        {
            if (byName is not null) return byName.GetValueOrDefault(part);
            foreach (var child in children)
                if (child.Segment == part) return child;
            return null;
        }

        internal Edge At(ref long offset)
        {
            if (ends is not null)
            {
                int i = Array.BinarySearch(ends, offset + 1);
                if (i < 0) i = ~i;
                if (i > 0) offset -= ends[i - 1];
                return children[i];
            }
            foreach (var child in children)
            {
                if (offset < child.Child.Size) return child;
                offset -= child.Child.Size;
            }
            throw new ArgumentOutOfRangeException(nameof(offset));
        }
    }
    private readonly Node root;
    private readonly CatalogId id;
    private readonly Dictionary<string, string> pinned = new(StringComparer.Ordinal);
    internal int Count { get; }

    internal SharedCatalogGraph(CatalogId id, CatalogShape shape, bool finite)
    {
        this.id = id;
        var nodes = new Dictionary<Func<CatalogShape>, Node>();
        var active = new HashSet<Type>();
        root = Build(shape, "auto:");
        Count = (int)(root.Size - (shape.Kind == CatalogKind.Object ? 1 : 0));
        foreach (var (name, path) in pinned)
            if (name != path && Locate(name) is { } edge && edge.Member?.FieldId is null) throw Duplicate(name);

        Node Resolve(Func<CatalogShape> describe, string path)
        {
            if (nodes.TryGetValue(describe, out var existing))
            {
                // A fixed local ID is absolute, even under an unpinned parent.
                if (existing.HasPinnedId) throw Duplicate(path);
                return existing;
            }
            var node = Build(describe(), path);
            nodes.Add(describe, node);
            return node;
        }

        Node Build(CatalogShape current, string path)
        {
            if (current.Kind == CatalogKind.Scalar) return new(current, [], 1, false);
            if (!finite && !active.Add(current.Type))
                throw new NotSupportedException("Recursive catalog path: " + path);
            var children = new List<Edge>();
            if (current.Kind == CatalogKind.Object)
            {
                foreach (var member in current.Members!.OrderBy(m => m.Identity.Id, StringComparer.Ordinal))
                {
                    var segment = "m:" + Encode(member.Identity.Id);
                    var next = Append(path, segment);
                    if (member.FieldId is { } name)
                    {
                        ArgumentException.ThrowIfNullOrWhiteSpace(name);
                        _ = Utf8.GetByteCount(name);
                        if (!pinned.TryAdd(name, next)) throw Duplicate(name);
                    }
                    children.Add(new(segment, member, Resolve(member.Shape, next)));
                }
            }
            else if (current.Kind is CatalogKind.Sequence or CatalogKind.KeyedSequence or CatalogKind.Map or CatalogKind.Set)
            {
                if (current.Kind == CatalogKind.Map)
                    children.Add(new("k", null, new(new(current.KeyType!, CatalogKind.Scalar), [], 1, false)));
                children.Add(new("e", null, Resolve(current.Element!, Append(path, "e"))));
            }
            else throw new NotSupportedException("Unsupported catalog shape: " + path);
            active.Remove(current.Type);
            long size = 1 + children.Sum(e => e.Child.Size);
            if (size > int.MaxValue + (path == "auto:" && current.Kind == CatalogKind.Object ? 1L : 0L))
                throw new NotSupportedException("Catalog exceeds Int32.MaxValue field definitions.");
            return new(current, children.ToArray(), size, children.Any(e => e.Member?.FieldId != null || e.Child.HasPinnedId));
        }
    }

    private static ArgumentException Duplicate(string id) => new("Duplicate field or group identity: " + id);
    private static string Append(string path, string part) => path == "auto:" ? path + part : path + "/" + part;

    private Edge? Locate(string path)
    {
        if (!path.StartsWith("auto:", StringComparison.Ordinal)) return null;
        var edge = new Edge("", null, root);
        if (path.Length == 5) return edge;
        foreach (var part in path[5..].Split('/'))
        {
            edge = edge.Child.Find(part);
            if (edge is null) return null;
        }
        return edge;
    }

    private string? PathOf(FieldReference reference)
    {
        if (reference.CatalogId != id) return null;
        string name = reference.FieldId.Value;
        if (pinned.TryGetValue(name, out var path)) return path;
        if (name == "auto:" && root.Shape.Kind == CatalogKind.Object) return null;
        return Locate(name) is { } edge && edge.Member?.FieldId is null ? name : null;
    }

    internal FieldDefinition? Find(FieldReference reference)
        => PathOf(reference) is { } path ? Describe(path) : null;

    internal IEnumerable<FieldDefinition> Children(FieldReference? parent)
    {
        if (parent is null && root.Shape.Kind != CatalogKind.Object)
        {
            yield return Describe("auto:");
            yield break;
        }
        var path = parent is null ? "auto:" : PathOf(parent);
        if (path is null) yield break;
        foreach (var edge in Locate(path)!.Child.Children)
            yield return Describe(Append(path, edge.Segment));
    }

    internal FieldDefinition At(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        long offset = index + (root.Shape.Kind == CatalogKind.Object ? 1L : 0L);
        var node = root;
        var path = "auto:";
        while (offset > 0)
        {
            offset--;
            var edge = node.At(ref offset);
            path = Append(path, edge.Segment);
            node = edge.Child;
        }
        return Describe(path);
    }

    private FieldDefinition Describe(string path)
    {
        var edge = Locate(path)!;
        var node = edge.Child;
        var shape = node.Shape;
        FieldReference? parent = null;
        int slash = path.LastIndexOf('/');
        if (slash >= 0)
        {
            var prefix = path[..slash];
            parent = new(id, new(Locate(prefix)!.Member?.FieldId ?? prefix));
        }
        else if (path != "auto:" && root.Shape.Kind != CatalogKind.Object) parent = new(id, new("auto:"));
        var reference = new FieldReference(id, new(edge.Member?.FieldId ?? path));
        var member = edge.Member?.Identity;
        bool key = edge.Segment == "k";
        return shape.Kind switch
        {
            CatalogKind.Scalar => new(reference, parent, FieldKind.Scalar, shape.Type, member, key, null,
                key ? null : CatalogVariantDescriptor.Standard(shape.Type)),
            CatalogKind.Object => new(reference, parent, FieldKind.Group, null, member, false, null),
            _ => new(reference, parent, FieldKind.Repeated, null, member, false,
                new(shape.Kind, node.Children[^1].Child.Shape.Type, shape.KeyType))
        };
    }

    // Supply a finite subset to the ordinary metadata visitor. The evaluator
    // still uses the complete, original bound schema and physical row slots.
    internal CatalogShape Select(HashSet<FieldReference> requested)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reference in requested)
        {
            if (PathOf(reference) is not { } path) continue;
            while (paths.Add(path) && path.LastIndexOf('/') is >= 0 and var slash)
                path = path[..slash];
        }
        return SelectNode(root, "auto:", true);

        CatalogShape SelectNode(Node node, string path, bool mount)
        {
            var shape = node.Shape;
            if (shape.Kind == CatalogKind.Scalar) return shape;
            if (shape.Kind != CatalogKind.Object)
                return shape with { Element = () => SelectNode(node.Children[^1].Child, Append(path, "e"), paths.Contains(path)) };
            var members = new List<CatalogMember>();
            foreach (var edge in node.Children)
            {
                var next = Append(path, edge.Segment);
                // Keep occupied mount points visible when validating an extension.
                if (paths.Contains(next) || mount && edge.Member!.Identity.Id.StartsWith("catalog:", StringComparison.Ordinal))
                    members.Add(edge.Member! with { Shape = () => SelectNode(edge.Child, next, false) });
            }
            return shape with { Members = members };
        }
    }
}
