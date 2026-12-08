using ValueCollections;
using System.Globalization;

namespace StructuralInspection;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class GenerateInspectionAttribute : Attribute;
/// <summary>Default display resource type and key pattern for declared members.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Enum, Inherited = false)]
public sealed class InspectionResourceAttribute(Type resourceType) : Attribute
{
    public Type ResourceType { get; } = resourceType ?? throw new ArgumentNullException(nameof(resourceType));
    public string KeyPattern { get; set; } = ResourceKeyPattern.Default;
}

/// <summary>Explicit display resource key, optionally overriding the default resource type.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class InspectionResourceKeyAttribute(string key) : Attribute
{
    public string Key { get; } = key;
    public Type? ResourceType { get; set; }
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionKeyAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionIgnoreAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class InspectionAtomicAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
public sealed class InspectionStructuralAttribute : Attribute;
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class InspectionIdAttribute(string id) : Attribute
{
    public string Id { get; } = id;
}

/// <summary>Explicit scope of a property-level presentation override.</summary>
public enum InspectionFormatTarget { Value, Element, Key }

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class InspectionFormatterAttribute(Type formatterType) : Attribute
{
    public Type FormatterType { get; } = formatterType;
    public InspectionFormatTarget Target { get; set; }
}

/// <summary>Statically dispatched presentation policy. Returning null selects standard display.</summary>
public interface IInspectionFormatter<T>
{
    static abstract string? Format(T value, CultureInfo culture);
}

public abstract record PathSegment
{
    public virtual string GetDisplayName() => GetDisplayName(PresentationContext.Current);
    public virtual string GetDisplayName(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return GetDisplayName(context.Culture);
    }
    public virtual string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return ToString() ?? "";
    }
}
/// <summary>Language-independent member identity with an optional generated display-name accessor.</summary>
public sealed record Member(string Id) : PathSegment
{
    public string Id { get; } = !string.IsNullOrWhiteSpace(Id) ? Id :
        throw new ArgumentException("Member ID must be nonempty.", nameof(Id));
    /// <summary>Original declared member name, independent of the stable identity.</summary>
    public string OriginalName { get; } = Id;
    /// <summary>Declaring type metadata; not part of member identity.</summary>
    public Type? DeclaringType { get; }

    public Member(string id, string originalName, Type declaringType) : this(id)
    {
        OriginalName = !string.IsNullOrWhiteSpace(originalName) ? originalName :
            throw new ArgumentException("Original name must be nonempty.", nameof(originalName));
        DeclaringType = declaringType ?? throw new ArgumentNullException(nameof(declaringType));
    }

    public Member(string id, string originalName, Type declaringType,
        Func<string?> displayName, Func<CultureInfo, string?> localizedDisplayName)
        : this(id, originalName, declaringType)
    {
        this.displayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
        this.localizedDisplayName = localizedDisplayName ?? throw new ArgumentNullException(nameof(localizedDisplayName));
    }

    private readonly Func<string?>? displayName;
    private readonly Func<CultureInfo, string?>? localizedDisplayName;

    public Member(string id, Func<string?> displayName) : this(id)
        => this.displayName = displayName ?? throw new ArgumentNullException(nameof(displayName));

    /// <summary>Resolves the name at display time, using the resource accessor's current UI culture.</summary>
    public override string GetDisplayName() => displayName?.Invoke() ?? OriginalName;

    public Member(string id, Func<string?> displayName, Func<CultureInfo, string?> localizedDisplayName)
        : this(id, displayName)
        => this.localizedDisplayName = localizedDisplayName ?? throw new ArgumentNullException(nameof(localizedDisplayName));

    public override string GetDisplayName(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return GetDisplayName(context.UICulture);
    }

    public override string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return localizedDisplayName is null ? GetDisplayName() : localizedDisplayName(culture) ?? OriginalName;
    }

    // Presentation metadata must not affect identity, equality, or path hashing.
    public bool Equals(Member? other) => other is not null && StringComparer.Ordinal.Equals(Id, other.Id);
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);
}
// A comparer is semantic metadata, not presentation. The adapter also remembers
// the declared type, so keys from different typed domains cannot compare equal.
internal enum EqualityPolicyKind { Default, OrdinalString, OrdinalIgnoreCaseString, Explicit, Instance }

internal interface IInspectionEquality
{
    object Comparer { get; }
    Type ValueType { get; }
    EqualityPolicyKind Kind { get; }
    string? ExplicitId { get; }
    bool SameValue(object? a, object? b);
    bool SameKey(object? a, object? b);
    int Hash(object? value);
}

internal sealed class InspectionEquality<T> : IInspectionEquality
{
    private readonly IEqualityComparer<T> comparer;
    internal static readonly InspectionEquality<T> Default = new(EqualityComparer<T>.Default);

    internal InspectionEquality(IEqualityComparer<T> comparer, string? explicitId = null)
    {
        this.comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
        if (explicitId is not null)
        {
            if (string.IsNullOrWhiteSpace(explicitId))
                throw new ArgumentException("Policy ID must be nonempty.", nameof(explicitId));
            Kind = EqualityPolicyKind.Explicit;
            ExplicitId = explicitId;
        }
        else if (ReferenceEquals(comparer, EqualityComparer<T>.Default))
            Kind = EqualityPolicyKind.Default;
        else if (typeof(T) == typeof(string) && ReferenceEquals(comparer, StringComparer.Ordinal))
            Kind = EqualityPolicyKind.OrdinalString;
        else if (typeof(T) == typeof(string) && ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase))
            Kind = EqualityPolicyKind.OrdinalIgnoreCaseString;
        else
            Kind = EqualityPolicyKind.Instance;
    }

    public object Comparer => comparer;
    public Type ValueType => typeof(T);
    public EqualityPolicyKind Kind { get; }
    public string? ExplicitId { get; }
    public bool SameValue(object? a, object? b) =>
        a is null || b is null ? a is null && b is null :
        a is T x && b is T y && comparer.Equals(x, y);
    public bool SameKey(object? a, object? b)
        => (a is T || a is null && default(T) is null) &&
           (b is T || b is null && default(T) is null) &&
           comparer.Equals((T)a!, (T)b!);

    public int Hash(object? value) => value is T x ? comparer.GetHashCode(x) : 0;
}

internal static class InspectionIdentity
{
    // Legacy runtime adapters omit default metadata until their migration to typed nodes.
    internal static IInspectionEquality? Create<T>(IEqualityComparer<T> comparer)
        => ReferenceEquals(comparer, EqualityComparer<T>.Default) ? null : new InspectionEquality<T>(comparer);

    internal static IInspectionEquality CreateTyped<T>(IEqualityComparer<T>? comparer = null, string? explicitId = null)
        => explicitId is null && (comparer is null || ReferenceEquals(comparer, EqualityComparer<T>.Default))
            ? InspectionEquality<T>.Default
            : new InspectionEquality<T>(comparer ?? EqualityComparer<T>.Default, explicitId);

    internal static bool SamePolicy(IInspectionEquality? a, IInspectionEquality? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.ValueType != b.ValueType || a.Kind != b.Kind) return false;
        return a.Kind switch
        {
            EqualityPolicyKind.Explicit => StringComparer.Ordinal.Equals(a.ExplicitId, b.ExplicitId),
            EqualityPolicyKind.Instance => ReferenceEquals(a.Comparer, b.Comparer),
            _ => true
        };
    }

    internal static int PolicyHash(IInspectionEquality? policy)
    {
        if (policy is null) return 0;
        int identity = policy.Kind switch
        {
            EqualityPolicyKind.Explicit => StringComparer.Ordinal.GetHashCode(policy.ExplicitId!),
            EqualityPolicyKind.Instance => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(policy.Comparer),
            _ => 0
        };
        return HashCode.Combine(policy.ValueType, policy.Kind, identity);
    }

    internal static bool Equal(IInspectionEquality? policy, object? a, object? b) =>
        policy is null ? object.Equals(a, b) : policy.SameValue(a, b);
    internal static bool KeyEqual(IInspectionEquality? policy, object? a, object? b) =>
        policy is null ? object.Equals(a, b) : policy.SameKey(a, b);
    internal static int Hash(IInspectionEquality? policy, object? value) =>
        policy is null ? value?.GetHashCode() ?? 0 : HashCode.Combine(PolicyHash(policy), policy.Hash(value));
}
// One optional reference on default nodes. Nondefault metadata is immutable;
// the ordinary no-format/no-policy path allocates no metadata object.
internal sealed record NodeMetadata(
    Func<object?,CultureInfo,string?>? Formatter,
    Func<object?,CultureInfo,string?>? StandardFormatter,
    IInspectionEquality? Equality)
{
    internal static NodeMetadata? Create(Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? standardFormatter,IInspectionEquality? equality)
        => formatter is null && standardFormatter is null && equality is null ? null :
            new(formatter,standardFormatter,equality);
}
// Share the immutable default policy metadata per closed declared type.
internal static class DefaultNodeMetadata<T>
{
    internal static readonly NodeMetadata Instance = new(null, null, InspectionEquality<T>.Default);
}

internal sealed record GroupMetadata(IInspectionEquality? Key,IInspectionEquality? Value,object? Ordering);
public sealed record Element : PathSegment
{
    public object? Key { get; }
    public Element(object key) => Key = key ?? throw new ArgumentNullException(nameof(key));
    private readonly NodeMetadata? metadata;
    internal IInspectionEquality? IdentityPolicy => metadata?.Equality;
    /// <summary>Explicit nondefault equality comparer; null means default equality.</summary>
    public object? CustomEqualityComparer => metadata?.Equality is { Kind: not EqualityPolicyKind.Default } policy ? policy.Comparer : null;
    /// <summary>Declared comparison type of the explicit comparer, or null for default equality.</summary>
    public Type? CustomEqualityType => metadata?.Equality is { Kind: not EqualityPolicyKind.Default } policy ? policy.ValueType : null;
    /// <summary>Typed identity domain; legacy untyped construction infers the runtime key type.</summary>
    public Type KeyType => metadata?.Equality?.ValueType ?? Key!.GetType();
    /// <summary>Caller-supplied semantic identity of the comparer, when explicitly configured.</summary>
    public string? ExplicitEqualityPolicyId => metadata?.Equality?.ExplicitId;

    /// <summary>Creates a typed key using the supplied comparer. Equal explicit IDs within the
    /// same declared domain require equivalent equality and hash behavior.</summary>
    public static Element Create<TKey>(TKey key, IEqualityComparer<TKey>? comparer = null,
        string? policyId = null) where TKey : notnull
        => new(key, comparer is null && policyId is null
            ? DefaultNodeMetadata<TKey>.Instance
            : NodeMetadata.Create(null, null, InspectionIdentity.CreateTyped(comparer, policyId)));

    internal static Element CreateFormatted<TKey>(TKey key, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter, IInspectionEquality? policy)
        where TKey : notnull
        => new(key, formatter is null && standardFormatter is null && policy is null
            ? DefaultNodeMetadata<TKey>.Instance
            : NodeMetadata.Create(formatter, standardFormatter, policy ?? InspectionEquality<TKey>.Default));

    private Element(object? key, NodeMetadata? metadata, bool allowNull = false)
    {
        if (!allowNull) ArgumentNullException.ThrowIfNull(key);
        Key = key;
        this.metadata = metadata;
    }

    /// <summary>Creates a native set identity; null is supported when T permits it.
    /// Map and explicit sequence keys still require non-null values.</summary>
    public static Element CreateSetElement<T>(T value, IEqualityComparer<T>? comparer = null,
        string? policyId = null)
        => CreateSetIdentity(value, null, null, InspectionIdentity.CreateTyped(comparer, policyId));

    internal static Element CreateSetIdentity<T>(T value, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter, IInspectionEquality policy)
        => new(value, ReferenceEquals(policy, InspectionEquality<T>.Default) &&
            formatter is null && standardFormatter is null
            ? DefaultNodeMetadata<T>.Instance
            : NodeMetadata.Create(formatter, standardFormatter, policy), allowNull: true);

    internal Element(object key, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter, IInspectionEquality? equality)
        : this(key) => metadata=NodeMetadata.Create(formatter,standardFormatter,equality);

    public Element(object key, Func<object?, CultureInfo, string?> formatter)
        : this(key,formatter??throw new ArgumentNullException(nameof(formatter)),null,null) { }

    public Element(object key, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter) : this(key,formatter,standardFormatter,null) { }

    public override string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return GetDisplayName(PresentationContext.ForCulture(culture));
    }

    public override string GetDisplayName(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return metadata?.Formatter?.Invoke(Key,context.Culture) ??
            metadata?.StandardFormatter?.Invoke(Key,context.UICulture) ??
            DisplayFormatting.Format(Key,context.Culture);
    }

    public bool Equals(Element? other) => other is not null &&
        InspectionIdentity.SamePolicy(metadata?.Equality,other.metadata?.Equality) && InspectionIdentity.KeyEqual(metadata?.Equality,Key,other.Key);
    public override int GetHashCode() => InspectionIdentity.Hash(metadata?.Equality,Key);
}
public sealed record Index(int Position) : PathSegment
{
    public int Position { get; } = Position >= 0 ? Position :
        throw new ArgumentOutOfRangeException(nameof(Position));
    public override string GetDisplayName(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return Position.ToString(culture);
    }
}

public enum GroupKind { Object, Sequence, KeyedSequence, Map, Set }
public abstract record ValueTree;
public sealed record Scalar(object? Value) : ValueTree
{
    // Do not allow a with-expression to retain typed metadata while replacing
    // its value. Construct a new Scalar to choose a new value and presentation.
    public object? Value { get; } = Value;
    private readonly NodeMetadata? metadata;
    /// <summary>Explicit nondefault equality comparer; null means default equality.</summary>
    public object? CustomEqualityComparer => metadata?.Equality is { Kind: not EqualityPolicyKind.Default } policy ? policy.Comparer : null;
    /// <summary>Declared comparison type of the explicit comparer, or null for default equality.</summary>
    public Type? CustomEqualityType => metadata?.Equality is { Kind: not EqualityPolicyKind.Default } policy ? policy.ValueType : null;
    /// <summary>Typed comparison domain; legacy untyped construction infers the runtime type.</summary>
    public Type DeclaredType => metadata?.Equality?.ValueType ?? Value?.GetType() ?? typeof(object);
    /// <summary>Caller-supplied semantic identity of the comparer, when explicitly configured.</summary>
    public string? ExplicitEqualityPolicyId => metadata?.Equality?.ExplicitId;

    /// <summary>Creates a scalar with an explicit declared comparison domain, including for null values.
    /// Equal explicit policy IDs within the same domain require equivalent equality and hash behavior.</summary>
    public static Scalar Create<T>(T value, IEqualityComparer<T>? comparer = null, string? policyId = null)
        => new(value, comparer is null && policyId is null
            ? DefaultNodeMetadata<T>.Instance
            : NodeMetadata.Create(null, null, InspectionIdentity.CreateTyped(comparer, policyId)));

    internal static Scalar CreateFormatted<T>(T value, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter)
        => new(value, formatter is null && standardFormatter is null
            ? DefaultNodeMetadata<T>.Instance
            : NodeMetadata.Create(formatter, standardFormatter, InspectionEquality<T>.Default));

    private Scalar(object? value,NodeMetadata? metadata) : this(value) => this.metadata=metadata;
    internal Scalar WithEquality(IInspectionEquality policy) =>
        new(Value,NodeMetadata.Create(metadata?.Formatter,metadata?.StandardFormatter,policy));
    internal Scalar WithFormatter(Func<object?,CultureInfo,string?> formatter) =>
        new(Value,NodeMetadata.Create(formatter,metadata?.StandardFormatter,metadata?.Equality));

    public Scalar(object? value, Func<object?, CultureInfo, string?> formatter)
        : this(value,formatter??throw new ArgumentNullException(nameof(formatter)),null) { }

    public Scalar(object? value, Func<object?, CultureInfo, string?>? formatter,
        Func<object?, CultureInfo, string?>? standardFormatter)
        : this(value,NodeMetadata.Create(formatter,standardFormatter,null)) { }

    public string GetDisplayValue()=>GetDisplayValue(PresentationContext.Current);
    public string GetDisplayValue(CultureInfo culture)=>GetDisplayValue(PresentationContext.ForCulture(culture));
    public string GetDisplayValue(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return metadata?.Formatter?.Invoke(Value,context.Culture)??GetDefaultDisplayValue(context);
    }
    public string GetDefaultDisplayValue()=>GetDefaultDisplayValue(PresentationContext.Current);
    public string GetDefaultDisplayValue(CultureInfo culture)=>GetDefaultDisplayValue(PresentationContext.ForCulture(culture));
    public string GetDefaultDisplayValue(PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return metadata?.StandardFormatter?.Invoke(Value,context.UICulture)??DisplayFormatting.Format(Value,context.Culture);
    }

    public bool Equals(Scalar? other) => other is not null &&
        InspectionIdentity.SamePolicy(metadata?.Equality,other.metadata?.Equality) && InspectionIdentity.Equal(metadata?.Equality,Value,other.Value);
    public override int GetHashCode() => InspectionIdentity.Hash(metadata?.Equality,Value);
}

internal static class DisplayFormatting
{
    internal static string Format(object? value, CultureInfo culture)
        => value switch
        {
            null => "(null)",
            double x => x.ToString("R", culture),
            float x => x.ToString("R", culture),
            Half x => x.ToString("R", culture),
            decimal x => x.ToString("G", culture),
            DateTime x => x.ToString("O", culture),
            DateTimeOffset x => x.ToString("O", culture),
            DateOnly x => x.ToString("O", culture),
            TimeOnly x => x.ToString("O", culture),
            TimeSpan x => x.ToString("c", culture),
            Guid x => x.ToString("D"),
            IFormattable x => x.ToString(null, culture) ?? "",
            _ => value.ToString() ?? ""
        };
}
/// <summary>Presentation order is preserved; Object, Map and Set equality is order-independent.</summary>
public sealed record Group : ValueTree
{
    public GroupKind Kind { get; }
    public ValueArray<NamedValue> Children { get; }
    private ValueHashSet<NamedValue>? unordered;
    private readonly GroupMetadata? metadata;
    /// <summary>Explicit nondefault key (or priority) equality comparer; null means default or not applicable.</summary>
    public object? CustomKeyComparer => metadata?.Key is { Kind: not EqualityPolicyKind.Default } policy ? policy.Comparer : null;
    /// <summary>Declared key comparison domain, including for empty keyed groups.</summary>
    public Type? KeyType => metadata?.Key?.ValueType;
    /// <summary>Explicit nondefault element or value equality comparer; null means default or not applicable.</summary>
    public object? CustomValueComparer => metadata?.Value is { Kind: not EqualityPolicyKind.Default } policy ? policy.Comparer : null;
    /// <summary>Ordering comparer where order is semantic (priority queue); otherwise null.</summary>
    public object? OrderingComparer => metadata?.Ordering;

    public Group(GroupKind kind, ValueArray<NamedValue> children)
        : this(kind,ValidateChildren(kind, children),InferKeyPolicy(kind, children),null,null) { }

    /// <summary>Creates a keyed group with an explicit identity domain, including an empty group.
    /// Each child must carry the same effective identity policy.</summary>
    public static Group CreateKeyed<TKey>(GroupKind kind, ValueArray<NamedValue> children,
        IEqualityComparer<TKey>? comparer = null, string? policyId = null)
    {
        if (kind is not (GroupKind.Map or GroupKind.Set or GroupKind.KeyedSequence))
            throw new ArgumentException("A keyed group kind is required.", nameof(kind));
        var policy = InspectionIdentity.CreateTyped(comparer, policyId);
        ValidateChildren(kind, children);
        foreach (var child in children)
            if (!InspectionIdentity.SamePolicy(((Element)child.Name).IdentityPolicy, policy))
                throw new ArgumentException("Child identity policy differs from group identity policy.", nameof(children));
        return new Group(kind, children, policy, null);
    }

    private static IInspectionEquality? InferKeyPolicy(GroupKind kind, ValueArray<NamedValue> children)
    {
        if (kind is not (GroupKind.Map or GroupKind.Set or GroupKind.KeyedSequence) || children.Count == 0)
            return null;
        var first = (Element)children[0].Name;
        foreach (var child in children)
        {
            var key = (Element)child.Name;
            if (key.KeyType != first.KeyType ||
                !InspectionIdentity.SamePolicy(first.IdentityPolicy, key.IdentityPolicy))
                throw new ArgumentException("Keyed groups require one declared identity domain and policy.", nameof(children));
        }
        return first.IdentityPolicy;
    }

    // Generated record groups are usually small; avoid allocating a HashSet
    // for them. Runtime-created sequence/keyed groups validate their own
    // identities during traversal and use the internal constructor.
    private static ValueArray<NamedValue> ValidateChildren(GroupKind kind, ValueArray<NamedValue> children)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentNullException.ThrowIfNull(children);
        if (!ReferenceEquals(children.ElementComparer, EqualityComparer<NamedValue>.Default))
            throw new ArgumentException("Group children must use default NamedValue equality.", nameof(children));
        for (int i = 0; i < children.Count; i++)
        {
            var child = children[i] ?? throw new ArgumentException("Group children cannot be null.", nameof(children));
            bool valid = kind switch
            {
                GroupKind.Object => child.Name is Member,
                GroupKind.Sequence => child.Name is Index index && index.Position == i,
                GroupKind.KeyedSequence or GroupKind.Map => child.Name is Element { Key: not null },
                GroupKind.Set => child.Name is Element,
                _ => false
            };
            if (!valid) throw new ArgumentException("Child identity is incompatible with the group kind.", nameof(children));
        }
        // Contiguous positional indices are already unique.
        if (kind == GroupKind.Sequence) return children;
        if (children.Count <= 8)
        {
            for (int i=0;i<children.Count;i++)
            {
                var child=children[i] ?? throw new ArgumentException("Group children cannot be null.",nameof(children));
                for (int j=0;j<i;j++)
                    if (child.Name.Equals(children[j].Name))
                        throw new ArgumentException("Group child identities must be unique.",nameof(children));
            }
        }
        else
        {
            var names=new HashSet<PathSegment>(children.Count);
            foreach(var child in children)
                if (child is null || !names.Add(child.Name))
                    throw new ArgumentException("Group children must be non-null and have unique identities.",nameof(children));
        }
        return children;
    }
    internal Group(GroupKind kind, ValueArray<NamedValue> children,
        IInspectionEquality? keyPolicy,IInspectionEquality? valuePolicy,object? orderingPolicy=null)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        Kind = kind;
        Children = children ?? throw new ArgumentNullException(nameof(children));
        metadata=keyPolicy is null && valuePolicy is null && orderingPolicy is null ? null : new(keyPolicy,valuePolicy,orderingPolicy);
    }
    internal bool SamePolicy(Group other) => GetPolicyChanges(other)==CollectionPolicyChange.None;

    /// <summary>Compares semantic domain and comparer identities, independently of children and display.</summary>
    public CollectionPolicyChange GetPolicyChanges(Group other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var result=Kind==other.Kind?CollectionPolicyChange.None:CollectionPolicyChange.Domain;
        if(!InspectionIdentity.SamePolicy(metadata?.Key,other.metadata?.Key))result|=CollectionPolicyChange.KeyEquality;
        if(!InspectionIdentity.SamePolicy(metadata?.Value,other.metadata?.Value))result|=CollectionPolicyChange.ValueEquality;
        if(!ReferenceEquals(metadata?.Ordering,other.metadata?.Ordering))result|=CollectionPolicyChange.Ordering;
        return result;
    }

    private bool IsUnordered => Kind is GroupKind.Object or GroupKind.Map or GroupKind.Set;

    // Generated groups have unique member/element identities. Cache the unordered
    // projection only when needed; it is excluded from equality and display.
    private ValueHashSet<NamedValue> Unordered()
    {
        var current = Volatile.Read(ref unordered);
        if (current is not null) return current;
        var created = Children.ToValueHashSet();
        return Interlocked.CompareExchange(ref unordered, created, null) ?? created;
    }

    public bool Equals(Group? other) => ReferenceEquals(this, other) ||
        other is not null && SamePolicy(other) &&
        (IsUnordered ? Unordered().Equals(other.Unordered()) : Children.Equals(other.Children));

    public override int GetHashCode()
    {
        var h=HashCode.Combine(Kind,IsUnordered ? Unordered().GetHashCode() : Children.GetHashCode());
        return metadata is null ? h :
            HashCode.Combine(h,InspectionIdentity.PolicyHash(metadata.Key),InspectionIdentity.PolicyHash(metadata.Value),
                metadata.Ordering is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(metadata.Ordering));
    }
}
public sealed record NamedValue(PathSegment Name, ValueTree Value)
{
    public PathSegment Name { get; } = Name ?? throw new ArgumentNullException(nameof(Name));
    public ValueTree Value { get; } = Value ?? throw new ArgumentNullException(nameof(Value));
}

[Flags]
public enum CollectionPolicyChange { None=0, Domain=1, KeyEquality=2, ValueEquality=4, Ordering=8 }

public enum ChangeKind { Added, Removed, Modified, Reordered }

/// <summary>One semantic change. Path is leaf-first; an empty path identifies the root.</summary>
public abstract record Change
{
    private protected Change(ValueStack<PathSegment> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!ReferenceEquals(path.ElementComparer, EqualityComparer<PathSegment>.Default))
            throw new ArgumentException("Paths must use default PathSegment equality.", nameof(path));
        Path = path;
    }

    public ValueStack<PathSegment> Path { get; }
    internal abstract ChangeKind KindCore { get; }
    public ChangeKind Kind => KindCore;

    // Computed/read-only projections for consumers during the staged migration.
    // The variant owns its payload; no nullable union fields are stored here.
    public virtual ValueTree? Before => null;
    public virtual ValueTree? After => null;
    public virtual int? BeforeIndex => null;
    public virtual int? AfterIndex => null;

    /// <summary>Identifies domain and comparer changes on two group snapshots.</summary>
    public CollectionPolicyChange PolicyChanges => Before is Group before && After is Group after
        ? before.GetPolicyChanges(after) : CollectionPolicyChange.None;

    internal static int? ValidateIndex(int? index, string parameter)
        => index is < 0 ? throw new ArgumentOutOfRangeException(parameter) : index;
}

public sealed record Added : Change
{
    public Added(ValueStack<PathSegment> path, ValueTree after, int? afterIndex = null) : base(path)
    {
        After = after ?? throw new ArgumentNullException(nameof(after));
        AfterIndex = ValidateIndex(afterIndex, nameof(afterIndex));
    }

    internal override ChangeKind KindCore => ChangeKind.Added;
    public override ValueTree After { get; }
    public override int? AfterIndex { get; }
}

public sealed record Removed : Change
{
    public Removed(ValueStack<PathSegment> path, ValueTree before, int? beforeIndex = null) : base(path)
    {
        Before = before ?? throw new ArgumentNullException(nameof(before));
        BeforeIndex = ValidateIndex(beforeIndex, nameof(beforeIndex));
    }

    internal override ChangeKind KindCore => ChangeKind.Removed;
    public override ValueTree Before { get; }
    public override int? BeforeIndex { get; }
}

public sealed record Modified : Change
{
    public Modified(ValueStack<PathSegment> path, ValueTree before, ValueTree after) : base(path)
    {
        Before = before ?? throw new ArgumentNullException(nameof(before));
        After = after ?? throw new ArgumentNullException(nameof(after));
    }

    internal override ChangeKind KindCore => ChangeKind.Modified;
    public override ValueTree Before { get; }
    public override ValueTree After { get; }
}

/// <summary>A relative order change of surviving identities, not a list of move operations.</summary>
public sealed record Reordered : Change
{
    public Reordered(ValueStack<PathSegment> path, ValueArray<Element> beforeOrder,
        ValueArray<Element> afterOrder) : base(path)
    {
        ArgumentNullException.ThrowIfNull(beforeOrder);
        ArgumentNullException.ThrowIfNull(afterOrder);
        if (!ReferenceEquals(beforeOrder.ElementComparer, EqualityComparer<Element>.Default)
            || !ReferenceEquals(afterOrder.ElementComparer, EqualityComparer<Element>.Default))
            throw new ArgumentException("Reorder identities must use default Element equality.");

        if (beforeOrder.Count != afterOrder.Count || beforeOrder.Count < 2)
            throw new ArgumentException("A reorder requires the same surviving identities in both orders.");

        var first = beforeOrder[0] ?? throw new ArgumentException("Before order must contain non-null identities.",nameof(beforeOrder));
        var remaining = new HashSet<Element>(beforeOrder.Count);
        foreach (var key in beforeOrder)
        {
            if (key is null || key.Key is null || !remaining.Add(key))
                throw new ArgumentException("Before order must contain unique non-null identities.", nameof(beforeOrder));
            if(key.KeyType!=first.KeyType||!InspectionIdentity.SamePolicy(key.IdentityPolicy,first.IdentityPolicy))
                throw new ArgumentException("Reorder identities must use one declared domain and policy.",nameof(beforeOrder));
        }

        bool changed = false;
        for (int i = 0; i < afterOrder.Count; i++)
        {
            var key = afterOrder[i];
            if (key is null || key.Key is null || !remaining.Remove(key))
                throw new ArgumentException("After order must contain exactly the surviving identities once.", nameof(afterOrder));
            changed |= !beforeOrder[i].Equals(key);
        }
        if (!changed)
            throw new ArgumentException("Relative order must change.", nameof(afterOrder));

        BeforeOrder = beforeOrder;
        AfterOrder = afterOrder;
    }

    internal override ChangeKind KindCore => ChangeKind.Reordered;
    public ValueArray<Element> BeforeOrder { get; }
    public ValueArray<Element> AfterOrder { get; }
}

public static class InspectionPath
{
    public static ValueArray<PathSegment> RootFirst(this ValueStack<PathSegment> path)
        => path.Reverse().ToValueArray();
}

/// <summary>Null text denotes absent node, not a present null scalar. Display collisions never suppress a Change.</summary>
/// <summary>Explicit number/date and UI resource cultures, captured at the display boundary.</summary>
public sealed record PresentationContext
{
    public CultureInfo Culture { get; }
    public CultureInfo UICulture { get; }

    public PresentationContext(CultureInfo culture,CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);
        Culture=CultureInfo.ReadOnly(culture);
        UICulture=CultureInfo.ReadOnly(uiCulture);
    }

    public static PresentationContext Current => new(CultureInfo.CurrentCulture,CultureInfo.CurrentUICulture);
    public static PresentationContext ForCulture(CultureInfo culture)=>new(culture,culture);
}

public sealed record ScalarChangeDisplay(string Before,string After)
{
    public bool HasDisplayCollision=>StringComparer.Ordinal.Equals(Before,After);
}

public static class InspectionDisplay
{
    public static ScalarChangeDisplay? GetScalarDisplay(this Change change)
        => GetScalarDisplay(change,PresentationContext.Current);

    public static ScalarChangeDisplay? GetScalarDisplay(this Change change,CultureInfo culture)
        => GetScalarDisplay(change,PresentationContext.ForCulture(culture));

    /// <summary>Formats a genuine scalar-to-scalar modification without changing the requested
    /// representation. Identical strings are reported as a collision, not replaced.</summary>
    public static ScalarChangeDisplay? GetScalarDisplay(this Change change,PresentationContext context)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(context);
        return change is Modified { Before:Scalar b,After:Scalar a }&&!b.Equals(a)
            ? new(b.GetDisplayValue(context),a.GetDisplayValue(context)) : null;
    }
}
