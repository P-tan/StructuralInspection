using System.Collections.Immutable;
using System.Globalization;

namespace StructuralInspection;

// Internal during the v3 migration. The final namespace/API replaces v2 rather
// than shipping two competing result models.
public abstract record PathSegment
{
    private PathSegment() { }

    internal abstract bool IsRoot { get; }

    public sealed record Root : PathSegment
    {
        internal static Root Instance { get; } = new();
        private Root() { }
        internal override bool IsRoot => true;
    }

    public sealed record Member : PathSegment
    {
        public string Id { get; }
        internal string OriginalName { get; }
        internal Type? DeclaringType { get; }
        internal Func<CultureInfo, string?>? Label { get; }
        // Immutable declaration metadata; deliberately excluded from identity.
        internal ProjectionOverride? ProjectionDefaults { get; }

        internal Member(string id, string? originalName = null, Type? declaringType = null,
            Func<CultureInfo, string?>? label = null, ProjectionOverride? projectionDefaults = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Member ID must be nonempty.", nameof(id));
            Id = id;
            OriginalName = originalName ?? id;
            DeclaringType = declaringType;
            Label = label;
            ProjectionDefaults = projectionDefaults;
        }

        internal override bool IsRoot => false;
        public bool Equals(Member? other) => other is not null && StringComparer.Ordinal.Equals(Id, other.Id);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);
    }

    public sealed record Key : PathSegment
    {
        public object? Value { get; }
        public Type KeyType => Policy.ValueType;
        internal IInspectionEquality Policy { get; }

        internal Func<object?, CultureInfo, string?>? Formatter { get; }
        internal Func<object?, CultureInfo, string?>? StandardFormatter { get; }

        internal Key(object? value, IInspectionEquality policy,
            Func<object?, CultureInfo, string?>? formatter = null,
            Func<object?, CultureInfo, string?>? standardFormatter = null)
        {
            Value = value;
            Policy = policy;
            Formatter = formatter;
            StandardFormatter = standardFormatter;
        }

        internal static Key Create<T>(T value, IEqualityComparer<T>? comparer = null, string? policyId = null)
            where T : notnull
        {
            ArgumentNullException.ThrowIfNull(value);
            return new(value, InspectionIdentity.CreateTyped(comparer, policyId));
        }

        internal static Key CreateSetElement<T>(T value, IEqualityComparer<T>? comparer = null, string? policyId = null)
            => new(value, InspectionIdentity.CreateTyped(comparer, policyId));

        internal override bool IsRoot => false;
        public bool Equals(Key? other) => other is not null &&
            InspectionIdentity.SamePolicy(Policy, other.Policy) &&
            InspectionIdentity.KeyEqual(Policy, Value, other.Value);
        public override int GetHashCode() => InspectionIdentity.Hash(Policy, Value);
    }

    public sealed record Index : PathSegment
    {
        public int Position { get; }
        internal Index(int position)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            Position = position;
        }
        internal override bool IsRoot => false;
    }
}

public abstract record InspectionNode
{
    public PathSegment Segment { get; private init; }

    // Reuse the payload for a matched key with a different actual spelling.
    // Logical identity is unchanged; no subtree copy or revalidation is needed.
    internal InspectionNode WithEquivalentSegment(PathSegment segment)
        => Segment.Equals(segment) ? this with { Segment = segment }
            : throw new ArgumentException("The replacement must have the same logical identity.", nameof(segment));

    private InspectionNode(PathSegment segment)
        => Segment = segment ?? throw new ArgumentNullException(nameof(segment));

    // Content comparison ignores only this node's own segment, not descendant
    // identities. The full record equality includes the segment.
    internal abstract bool ContentEquals(InspectionNode other);

    public sealed record Scalar : InspectionNode
    {
        public object? Value { get; }
        public Type DeclaredType => Policy.ValueType;
        internal IInspectionEquality Policy { get; }

        internal Func<object?, CultureInfo, string?>? Formatter { get; }
        internal Func<object?, CultureInfo, string?>? StandardFormatter { get; }

        internal Scalar(PathSegment segment, object? value, IInspectionEquality policy,
            Func<object?, CultureInfo, string?>? formatter = null,
            Func<object?, CultureInfo, string?>? standardFormatter = null) : base(segment)
        {
            Value = value;
            Policy = policy ?? throw new ArgumentNullException(nameof(policy));
            Formatter = formatter;
            StandardFormatter = standardFormatter;
        }

        internal static Scalar Create<T>(PathSegment segment, T value,
            IEqualityComparer<T>? comparer = null, string? policyId = null)
            => new(segment, value, InspectionIdentity.CreateTyped(comparer, policyId));

        internal override bool ContentEquals(InspectionNode other)
            => other is Scalar scalar && InspectionIdentity.SamePolicy(Policy, scalar.Policy) &&
                InspectionIdentity.Equal(Policy, Value, scalar.Value);

        public bool Equals(Scalar? other) => ReferenceEquals(this, other) ||
            other is not null && base.Equals(other) && ContentEquals(other);

        public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), InspectionIdentity.Hash(Policy, Value));
    }

    public sealed record Group : InspectionNode
    {
        public GroupKind Kind { get; }
        public Type? KeyType => metadata?.Key?.ValueType;
        public InspectionArray<InspectionNode> Children { get; }
        internal Type? DeclaredType { get; }
        private readonly GroupMetadata? metadata;
        private HashSet<InspectionNode>? unordered;

        internal Group(PathSegment segment, GroupKind kind, ImmutableArray<InspectionNode> children,
            IInspectionEquality? keyPolicy = null, IInspectionEquality? valuePolicy = null,
            object? orderingPolicy = null, Type? declaredType = null) : base(segment)
        {
            if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
            if (children.IsDefault) throw new ArgumentException("Children must be initialized.", nameof(children));
            bool keyed = kind is GroupKind.Map or GroupKind.Set or GroupKind.KeyedSequence;
            // Priority queues are positional sequences, but retain priority
            // equality and ordering policies even when they are empty.
            bool prioritySequence = kind == GroupKind.Sequence && orderingPolicy is not null;
            if ((keyed || prioritySequence) != (keyPolicy is not null))
                throw new ArgumentException("Keyed groups and priority sequences require their declared key/priority policy.", nameof(keyPolicy));

            // Contiguous Sequence indices need no duplicate set. Small groups
            // avoid the allocation too; the final producer integration may
            // provide a validated construction path.
            HashSet<PathSegment>? seen = kind != GroupKind.Sequence && children.Length > 8
                ? new(children.Length) : null;
            for (int i = 0; i < children.Length; i++)
            {
                var child = children[i] ?? throw new ArgumentException("Child cannot be null.", nameof(children));
                bool valid = kind switch
                {
                    GroupKind.Object => child.Segment is PathSegment.Member,
                    GroupKind.Sequence => child.Segment is PathSegment.Index index && index.Position == i,
                    GroupKind.Map or GroupKind.KeyedSequence => child.Segment is PathSegment.Key { Value: not null },
                    GroupKind.Set => child.Segment is PathSegment.Key,
                    _ => false
                };
                if (!valid) throw new ArgumentException("Child identity is incompatible with the group kind.", nameof(children));
                if (keyed && !InspectionIdentity.SamePolicy(keyPolicy, ((PathSegment.Key)child.Segment).Policy))
                    throw new ArgumentException("Child identity policy differs from group policy.", nameof(children));
                if (kind == GroupKind.Sequence) continue;
                if (seen is not null)
                {
                    if (!seen.Add(child.Segment))
                        throw new ArgumentException("Duplicate child identity.", nameof(children));
                }
                else
                {
                    for (int j = 0; j < i; j++)
                        if (children[j].Segment.Equals(child.Segment))
                            throw new ArgumentException("Duplicate child identity.", nameof(children));
                }
            }

            Kind = kind;
            Children = new(children);
            DeclaredType = declaredType;
            metadata = keyPolicy is null && valuePolicy is null && orderingPolicy is null
                ? null : new(keyPolicy, valuePolicy, orderingPolicy);
        }

        internal CollectionPolicyChange GetPolicyChanges(Group other)
        {
            var result = Kind == other.Kind ? CollectionPolicyChange.None : CollectionPolicyChange.Domain;
            if (!InspectionIdentity.SamePolicy(metadata?.Key, other.metadata?.Key))
                result |= CollectionPolicyChange.KeyEquality;
            if (!InspectionIdentity.SamePolicy(metadata?.Value, other.metadata?.Value))
                result |= CollectionPolicyChange.ValueEquality;
            if (!ReferenceEquals(metadata?.Ordering, other.metadata?.Ordering))
                result |= CollectionPolicyChange.Ordering;
            return result;
        }

        private bool IsUnordered => Kind is GroupKind.Object or GroupKind.Map or GroupKind.Set;

        private HashSet<InspectionNode> Unordered()
        {
            var current = Volatile.Read(ref unordered);
            if (current is not null) return current;
            var created = new HashSet<InspectionNode>(Children);
            return Interlocked.CompareExchange(ref unordered, created, null) ?? created;
        }

        internal override bool ContentEquals(InspectionNode other)
            => other is Group group && GetPolicyChanges(group) == CollectionPolicyChange.None &&
                (IsUnordered ? Unordered().SetEquals(group.Unordered()) : Children.Equals(group.Children));

        public bool Equals(Group? other) => ReferenceEquals(this, other) ||
            other is not null && base.Equals(other) && ContentEquals(other);

        private int ChildrenHash()
        {
            if (IsUnordered)
            {
                int sum = 0, xor = 0;
                foreach (var child in Children)
                {
                    int hash = child.GetHashCode();
                    sum = unchecked(sum + hash);
                    xor ^= hash;
                }
                return HashCode.Combine(Children.Length, sum, xor);
            }
            var ordered = new HashCode();
            ordered.Add(Children.Length);
            foreach (var child in Children) ordered.Add(child);
            return ordered.ToHashCode();
        }

        public override int GetHashCode()
            => HashCode.Combine(base.GetHashCode(), Kind, ChildrenHash(),
                InspectionIdentity.PolicyHash(metadata?.Key),
                InspectionIdentity.PolicyHash(metadata?.Value),
                metadata?.Ordering is { } ordering ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(ordering) : 0);
    }
}
