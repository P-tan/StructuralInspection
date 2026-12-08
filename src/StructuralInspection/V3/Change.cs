using ValueCollections;

namespace StructuralInspection.V3;

internal abstract record Change
{
    public InspectionPath Path { get; }
    private Change(InspectionPath path) => Path = path ?? throw new ArgumentNullException(nameof(path));
    internal abstract bool IsStructural { get; }

    private static void ValidateNode(InspectionPath path, InspectionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!(path.LastSegment ?? PathSegment.Root.Instance).Equals(node.Segment))
            throw new ArgumentException("The payload must correspond to the logical path.", nameof(node));
    }

    private static int? ValidatePosition(InspectionPath path, int? index)
    {
        if (path.IsRoot) throw new ArgumentException("A root cannot be added or removed.", nameof(path));
        if (index is < 0) throw new ArgumentOutOfRangeException(nameof(index));
        if (path.LastSegment is PathSegment.Index position)
        {
            if (index is not null && index != position.Position)
                throw new ArgumentException("The position differs from the path index.", nameof(index));
            return position.Position;
        }
        if (index is not null && path.LastSegment is not PathSegment.Key)
            throw new ArgumentException("A member has no collection position.", nameof(index));
        return index;
    }

    public sealed record Added : Change
    {
        public InspectionNode After { get; }
        private readonly int? position;
        public int? AfterIndex => Path.LastSegment is PathSegment.Index index ? index.Position : position;
        internal Added(InspectionPath path, InspectionNode after, int? afterIndex = null) : base(path)
        {
            ValidateNode(path, after);
            var validated = ValidatePosition(path, afterIndex);
            position = path.LastSegment is PathSegment.Index ? null : validated;
            After = after;
        }
        internal override bool IsStructural => true;
    }

    public sealed record Removed : Change
    {
        public InspectionNode Before { get; }
        private readonly int? position;
        public int? BeforeIndex => Path.LastSegment is PathSegment.Index index ? index.Position : position;
        internal Removed(InspectionPath path, InspectionNode before, int? beforeIndex = null) : base(path)
        {
            ValidateNode(path, before);
            var validated = ValidatePosition(path, beforeIndex);
            position = path.LastSegment is PathSegment.Index ? null : validated;
            Before = before;
        }
        internal override bool IsStructural => true;
    }

    public sealed record Modified : Change
    {
        public InspectionNode Before { get; }
        public InspectionNode After { get; }
        public CollectionPolicyChange PolicyChanges =>
            Before is InspectionNode.Group b && After is InspectionNode.Group a
                ? b.GetPolicyChanges(a) : CollectionPolicyChange.None;

        internal Modified(InspectionPath path, InspectionNode before, InspectionNode after) : base(path)
        {
            ValidateNode(path, before);
            ValidateNode(path, after);
            Before = before;
            After = after;
        }
        internal override bool IsStructural => Before is InspectionNode.Group || After is InspectionNode.Group;
    }

    public sealed record Reordered : Change
    {
        public ValueArray<PathSegment.Key> BeforeOrder { get; }
        public ValueArray<PathSegment.Key> AfterOrder { get; }
        internal Reordered(InspectionPath path, ValueArray<PathSegment.Key> beforeOrder,
            ValueArray<PathSegment.Key> afterOrder) : base(path)
        {
            ArgumentNullException.ThrowIfNull(beforeOrder);
            ArgumentNullException.ThrowIfNull(afterOrder);
            if (!ReferenceEquals(beforeOrder.ElementComparer, EqualityComparer<PathSegment.Key>.Default) ||
                !ReferenceEquals(afterOrder.ElementComparer, EqualityComparer<PathSegment.Key>.Default))
                throw new ArgumentException("Reordered keys require default segment equality.");
            if (beforeOrder.Count != afterOrder.Count || beforeOrder.Count < 2)
                throw new ArgumentException("Reordered keys must contain at least two surviving identities.");
            var first = beforeOrder[0] ?? throw new ArgumentException("Null key segment.");
            var remaining = new HashSet<PathSegment.Key>(beforeOrder.Count);
            foreach (var key in beforeOrder)
                if (key is null || key.Value is null || !InspectionIdentity.SamePolicy(first.Policy, key.Policy) || !remaining.Add(key))
                    throw new ArgumentException("Reordered keys require a common policy and unique non-null values.");
            bool changed = false;
            for (int i = 0; i < afterOrder.Count; i++)
            {
                var key = afterOrder[i];
                if (key is null || key.Value is null || !remaining.Remove(key))
                    throw new ArgumentException("Reordered keys must have the same surviving identities.");
                changed |= !beforeOrder[i].Equals(key);
            }
            if (!changed) throw new ArgumentException("Relative order must change.");
            BeforeOrder = beforeOrder;
            AfterOrder = afterOrder;
        }
        internal override bool IsStructural => true;
    }
}
