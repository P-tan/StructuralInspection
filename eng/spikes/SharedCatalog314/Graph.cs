using StructuralInspection;

// Object + scalar paths only. Child plans are already bound to the configuration.
// The same CLR type can have different plans at two member sites.
internal sealed class Graph
{
    private sealed record Edge(CatalogMember Member, Node Child);
    private sealed record Node(CatalogShape Shape, Edge[] Edges, long Count);
    private readonly Node root;
    private readonly Dictionary<Func<CatalogShape>,Node> shared = [];
    internal int Plans => shared.Count + 1;
    internal long Count => root.Count - 1; // no public entry for the root

    internal Graph(CatalogShape shape) => root = Build(shape, []);

    private Node Build(CatalogShape shape, HashSet<Type> active)
    {
        if (shape.Kind == CatalogKind.Scalar) return new(shape, [], 1);
        if (shape.Kind != CatalogKind.Object || !active.Add(shape.Type)) throw new NotSupportedException();
        long count = 1;
        var edges = new List<Edge>();
        foreach (var member in shape.Members!.OrderBy(m => m.Identity.Id, StringComparer.Ordinal))
        {
            if (member.FieldId != null) throw new NotSupportedException("Only automatic IDs for this probe.");
            if (!shared.TryGetValue(member.Shape, out var child))
            {
                child = Build(member.Shape(), active);
                shared.Add(member.Shape, child);
            }
            edges.Add(new(member, child));
            count = checked(count + child.Count);
        }
        active.Remove(shape.Type);
        return new(shape, edges.ToArray(), count);
    }

    internal string IdAt(long index)
    {
        if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
        var parts = new List<string>();
        Node node = root;
        while (true)
        {
            foreach (var edge in node.Edges)
            {
                if (index >= edge.Child.Count) { index -= edge.Child.Count; continue; }
                parts.Add("m:" + FieldPathEncoding.Encode(edge.Member.Identity.Id));
                if (index-- == 0) return "auto:" + string.Join("/", parts);
                node = edge.Child;
                break;
            }
        }
    }

    // Supply only the requested branch to the existing metadata visitor.
    // No changes to the underlying inspection plan, comparison, or selection code.
    internal CatalogShape Select(string id)
    {
        if (!id.StartsWith("auto:", StringComparison.Ordinal)) throw new ArgumentException(nameof(id));
        var segments = id[5..].Split('/');
        CatalogShape Pick(Node node, int i)
        {
            if (i == segments.Length && node.Shape.Kind == CatalogKind.Scalar) return node.Shape;
            var edge = node.Edges.Single(e => "m:" + FieldPathEncoding.Encode(e.Member.Identity.Id) == segments[i]);
            var child = Pick(edge.Child, i + 1);
            return node.Shape with { Members = [edge.Member with { Shape = () => child }] };
        }
        return Pick(root, 0);
    }
}
