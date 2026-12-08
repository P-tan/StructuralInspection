using System.Collections.Frozen;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using ValueCollections;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("StructuralInspection.Tests")]

namespace StructuralInspection;

/// <summary>Immutable per-operation configuration. Comparers and delegates supplied by
/// callers must themselves be stable and thread-safe.</summary>
public sealed class InspectionOptions
{
    internal InspectionOptions(Dictionary<RuleAddress, OptionRule> rules)
        => Rules = rules.ToFrozenDictionary();

    internal FrozenDictionary<RuleAddress, OptionRule> Rules { get; }

    // Cache ownership follows the immutable options snapshot. Weak keys avoid
    // rooting otherwise collectible schema types or generated descriptor sets.
    private readonly ConditionalWeakTable<object,Lazy<object>> plans = new();
    internal TPlan GetPlan<TPlan>(object key,Func<TPlan> factory) where TPlan:class
        => (TPlan)plans.GetValue(key,_=>new Lazy<object>(()=>factory())).Value;

    internal void ValidateMembers(Type owner,IEnumerable<MemberInfo> members)
    {
        var available=members.ToArray();
        foreach(var pair in Rules)
            if(pair.Key.DeclaredType==owner&&pair.Key.Member is MemberInfo member&&!available.Any(candidate=>RuleAddress.SameMember(candidate,member)))
                throw new NotSupportedException($"No effective declared member for {owner}.{member.Name}.");
    }

    // The containing declared type scopes a selected member; type-level
    // decomposition/equality/formatting are scoped to its declared value type.
    internal object? Resolve(Type containingType, MemberInfo? member, Type valueType,
        OptionAxis axis, object? memberAttribute = null, object? typeAttribute = null,
        object? defaultValue = null)
    {
        if (member is not null && Rules.TryGetValue(new(containingType,member,axis),out var local))
            return local.Value;
        if (Rules.TryGetValue(new(valueType,null,axis),out var global))
            return global.Value;
        return memberAttribute ?? typeAttribute ?? defaultValue;
    }

    public static InspectionOptions Empty { get; } = new([]);
    public static InspectionOptionsBuilder CreateBuilder() => new();
}

internal enum OptionAxis { Projection, Decomposition, Equality, Identity, DisplayName, Formatter }
internal enum Projection { Include, Ignore }
internal enum Decomposition { Atomic, Structural }

internal readonly record struct RuleAddress(Type DeclaredType, MemberInfo? Member, OptionAxis Axis)
{
    // Reflection may expose the same inherited member through a different
    // ReflectedType. The declared slot, not that lookup context, is its identity.
    internal static bool SameMember(MemberInfo? a,MemberInfo? b)
        => ReferenceEquals(a,b)||a is not null&&b is not null&&
            a.DeclaringType==b.DeclaringType&&a.MemberType==b.MemberType&&
            StringComparer.Ordinal.Equals(a.Name,b.Name);

    public bool Equals(RuleAddress other)
        => DeclaredType==other.DeclaredType&&Axis==other.Axis&&SameMember(Member,other.Member);
    public override int GetHashCode()
        => HashCode.Combine(DeclaredType,Axis,Member?.DeclaringType,Member?.MemberType,Member?.Name);
}
internal sealed record OptionRule(object Value);

internal sealed record EqualityRule<T>(IEqualityComparer<T> Comparer, string? PolicyId)
{
    internal IInspectionEquality Policy => InspectionIdentity.CreateTyped(Comparer, PolicyId);
}

internal sealed record FormatterRule<T>(Func<T, CultureInfo, string?> Format);

// The backend provides accessors; rule registration supplies the closed typed
// composition. This does not require runtime tuple construction or Compile().
internal interface IKeyAccessorSource<T>
{
    Func<T,TValue> Get<TValue>(MemberInfo member);
    Func<object?,CultureInfo,string?>? GetKeyFormatter(MemberInfo member);
}

internal interface IKeyPlanFactory<T,TPlan>
{
    TPlan Positional();
    TPlan Keyed<TKey>(Func<T,TKey> key, IEqualityComparer<TKey> comparer,
        string? policyId,Func<object?,CultureInfo,string?>? standardFormatter) where TKey:notnull;
}

internal interface IKeyRule<T>
{
    Type KeyType { get; }
    TPlan Bind<TPlan>(IKeyAccessorSource<T> accessors, IKeyPlanFactory<T,TPlan> factory);
}

internal sealed record PositionalRule<T> : IKeyRule<T>
{
    public Type KeyType => typeof(void);
    public TPlan Bind<TPlan>(IKeyAccessorSource<T> accessors,IKeyPlanFactory<T,TPlan> factory)
        => factory.Positional();
}

internal sealed record KeyRule<T,TKey>(MemberInfo First, MemberInfo? Second,
    IEqualityComparer<TKey> Comparer,string? PolicyId,
    Func<IKeyAccessorSource<T>,Func<T,TKey>> BindKey) : IKeyRule<T> where TKey:notnull
{
    public Type KeyType => typeof(TKey);
    internal IInspectionEquality Policy => InspectionIdentity.CreateTyped(Comparer,PolicyId);
    public TPlan Bind<TPlan>(IKeyAccessorSource<T> accessors,IKeyPlanFactory<T,TPlan> factory)
        => factory.Keyed(BindKey(accessors),Comparer,PolicyId,
            Second is null?accessors.GetKeyFormatter(First):null);
}

internal sealed record ComputedKeyRule<T,TKey>(Func<T,TKey> Selector,
    IEqualityComparer<TKey> Comparer, string? PolicyId) : IKeyRule<T> where TKey:notnull
{
    public Type KeyType => typeof(TKey);

    public TPlan Bind<TPlan>(IKeyAccessorSource<T> accessors, IKeyPlanFactory<T,TPlan> factory)
        => factory.Keyed(value =>
        {
            if (value is null) throw new ArgumentException("A keyed sequence element cannot be null.");
            var key = Selector(value);
            if (key is null) throw new ArgumentException("Inspection keys cannot be null.");
            return key;
        }, Comparer, PolicyId, null);
}

internal static class KeyRules
{
    internal static KeyRule<T,K> Single<T,K>(MemberInfo member,IEqualityComparer<K>? comparer,string? policyId)
        where K:notnull
        => new(member,null,comparer??EqualityComparer<K>.Default,policyId,source=>
        {
            var read=source.Get<K>(member);
            return value=>
            {
                if(value is null)throw new ArgumentException("A keyed sequence element cannot be null.");
                var key=read(value);
                if(key is null)throw new ArgumentException("Inspection keys cannot be null.");
                return key;
            };
        });

    internal static KeyRule<T,(A,B)> Pair<T,A,B>(MemberInfo first,MemberInfo second,
        IEqualityComparer<(A,B)>? comparer,string? policyId) where A:notnull where B:notnull
        => new(first,second,comparer??EqualityComparer<(A,B)>.Default,policyId,source=>
        {
            var readFirst=source.Get<A>(first);
            var readSecond=source.Get<B>(second);
            return value=>
            {
                if(value is null)throw new ArgumentException("A keyed sequence element cannot be null.");
                var a=readFirst(value);
                var b=readSecond(value);
                if(a is null||b is null)throw new ArgumentException("Inspection key components cannot be null.");
                return (a,b);
            };
        });
}

internal static class InspectionSelector
{
    internal static MemberInfo Resolve<T, TValue>(Expression<Func<T, TValue>> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        if (selector.Body is not MemberExpression member ||
            member.Expression != selector.Parameters[0])
            throw new ArgumentException("A direct instance property or field selector is required.", nameof(selector));

        bool supported = member.Member switch
        {
            PropertyInfo p => p.GetMethod is { IsPublic: true, IsStatic: false } &&
                p.GetIndexParameters().Length == 0 && p.PropertyType == typeof(TValue),
            FieldInfo f => f.IsPublic && !f.IsStatic && f.FieldType == typeof(TValue),
            _ => false
        };
        if (!supported)
            throw new ArgumentException("The selector must identify a public readable instance member with its exact type.", nameof(selector));

        return member.Member;
    }
}

/// <summary>Mutable configuration builder. Build creates an independent immutable snapshot.</summary>
public sealed class InspectionOptionsBuilder
{
    private readonly Dictionary<RuleAddress, OptionRule> rules = [];

    public InspectionTypeOptions<T> For<T>() => new(this);

    public InspectionOptions Build() => rules.Count == 0 ? InspectionOptions.Empty : new(rules);

    internal void Add(Type type, MemberInfo? member, OptionAxis axis, object value)
    {
        var address = new RuleAddress(type, member, axis);
        if (rules.TryGetValue(address, out var existing))
        {
            if (ReferenceEquals(existing.Value, value) ||
                value is Enum && existing.Value.Equals(value) ||
                value is string text && existing.Value is string previous && StringComparer.Ordinal.Equals(text, previous))
                return;
            throw new InvalidOperationException($"Conflicting {axis} rules for {type}.{member?.Name ?? "(type)"}.");
        }
        rules.Add(address, new(value));
    }
}

/// <summary>Configuration of the exact declared type T.</summary>
public sealed class InspectionTypeOptions<T>
{
    private readonly InspectionOptionsBuilder builder;
    internal InspectionTypeOptions(InspectionOptionsBuilder builder) => this.builder = builder;

    public InspectionMemberOptions<T,TValue> Member<TValue>(Expression<Func<T,TValue>> selector)
        => new(builder, InspectionSelector.Resolve(selector));

    public InspectionTypeOptions<T> Atomic() => Set(OptionAxis.Decomposition, Decomposition.Atomic);
    public InspectionTypeOptions<T> Structural() => Set(OptionAxis.Decomposition, Decomposition.Structural);

    public InspectionTypeOptions<T> Equality(IEqualityComparer<T> comparer, string? policyId = null)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        _ = InspectionIdentity.CreateTyped(comparer, policyId);
        return Set(OptionAxis.Equality, new EqualityRule<T>(comparer, policyId));
    }

    public InspectionTypeOptions<T> Formatter(Func<T,CultureInfo,string?> formatter)
        => Set(OptionAxis.Formatter,new FormatterRule<T>(formatter ?? throw new ArgumentNullException(nameof(formatter))));

    public InspectionTypeOptions<T> Key<TKey>(Expression<Func<T,TKey>> selector,
        IEqualityComparer<TKey>? comparer = null, string? policyId = null) where TKey:notnull
    {
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(OptionAxis.Identity,KeyRules.Single<T,TKey>(InspectionSelector.Resolve(selector),comparer,policyId));
    }

    public InspectionTypeOptions<T> Key<T1,T2>(Expression<Func<T,T1>> first, Expression<Func<T,T2>> second,
        IEqualityComparer<(T1,T2)>? comparer = null, string? policyId = null)
        where T1:notnull where T2:notnull
    {
        var a=InspectionSelector.Resolve(first);
        var b=InspectionSelector.Resolve(second);
        if (RuleAddress.SameMember(a,b)) throw new ArgumentException("Composite key components must be distinct.",nameof(second));
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(OptionAxis.Identity,KeyRules.Pair<T,T1,T2>(a,b,comparer,policyId));
    }

    /// <summary>計算済みのキーセレクターで要素の比較用Identityを設定します。</summary>
    /// <typeparam name="TKey">非nullのキー型。</typeparam>
    /// <param name="selector">安定した副作用のないキーセレクター。タプルやrecordを返すことができます。</param>
    /// <param name="comparer">キーの等価比較器。nullの場合は既定比較器。</param>
    /// <param name="policyId">比較ポリシーの明示的な識別子。</param>
    /// <returns>この型の設定オブジェクト。</returns>
    /// <remarks>戻り値自体は非nullかつコレクション内で一意である必要があります。
    /// メンバー由来の表示書式は推論しません。</remarks>
    public InspectionTypeOptions<T> KeyBy<TKey>(Func<T,TKey> selector,
        IEqualityComparer<TKey>? comparer = null, string? policyId = null) where TKey:notnull
    {
        ArgumentNullException.ThrowIfNull(selector);
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(OptionAxis.Identity,new ComputedKeyRule<T,TKey>(selector,comparer??EqualityComparer<TKey>.Default,policyId));
    }

    public InspectionTypeOptions<T> Positional() => Set(OptionAxis.Identity,new PositionalRule<T>());

    private InspectionTypeOptions<T> Set(OptionAxis axis, object value)
    {
        builder.Add(typeof(T),null,axis,value);
        return this;
    }
}

/// <summary>Per-member configuration scoped to the declared containing type T.</summary>
public sealed class InspectionMemberOptions<T,TValue>
{
    private readonly InspectionOptionsBuilder builder;
    private readonly MemberInfo member;
    internal InspectionMemberOptions(InspectionOptionsBuilder builder, MemberInfo member)
    {
        this.builder=builder;
        this.member=member;
    }

    public InspectionMemberOptions<T,TValue> Ignore() => Set(OptionAxis.Projection,Projection.Ignore);
    public InspectionMemberOptions<T,TValue> Include() => Set(OptionAxis.Projection,Projection.Include);
    public InspectionMemberOptions<T,TValue> Atomic() => Set(OptionAxis.Decomposition,Decomposition.Atomic);
    public InspectionMemberOptions<T,TValue> Structural() => Set(OptionAxis.Decomposition,Decomposition.Structural);

    public InspectionMemberOptions<T,TValue> Equality(IEqualityComparer<TValue> comparer, string? policyId = null)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(OptionAxis.Equality,new EqualityRule<TValue>(comparer,policyId));
    }

    public InspectionMemberOptions<T,TValue> DisplayName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Set(OptionAxis.DisplayName,name);
    }

    public InspectionMemberOptions<T,TValue> Formatter(Func<TValue,CultureInfo,string?> formatter)
        => Set(OptionAxis.Formatter,new FormatterRule<TValue>(formatter ?? throw new ArgumentNullException(nameof(formatter))));

    public InspectionElementOptions<T,TElement> Elements<TElement>()
    {
        if (!typeof(IReadOnlyCollection<TElement>).IsAssignableFrom(typeof(TValue)) ||
            typeof(IReadOnlySet<TElement>).IsAssignableFrom(typeof(TValue)) ||
            typeof(TValue).GetInterfaces().Append(typeof(TValue)).Any(i=>i.IsGenericType &&
                (i.GetGenericTypeDefinition()==typeof(IReadOnlyDictionary<,>) ||
                 i.GetGenericTypeDefinition()==typeof(IValuePriorityQueue<,>))))
            throw new InvalidOperationException("Explicit element keys require a compatible declared sequence.");
        return new(builder,member);
    }

    private InspectionMemberOptions<T,TValue> Set(OptionAxis axis,object value)
    {
        builder.Add(typeof(T),member,axis,value);
        return this;
    }
}

/// <summary>Identity override for a specific declared collection member.</summary>
public sealed class InspectionElementOptions<T,TElement>
{
    private readonly InspectionOptionsBuilder builder;
    private readonly MemberInfo member;
    internal InspectionElementOptions(InspectionOptionsBuilder builder,MemberInfo member)
    {
        this.builder=builder;
        this.member=member;
    }

    public InspectionElementOptions<T,TElement> Positional()
        => Set(new PositionalRule<TElement>());

    public InspectionElementOptions<T,TElement> Key<TKey>(Expression<Func<TElement,TKey>> selector,
        IEqualityComparer<TKey>? comparer = null, string? policyId = null) where TKey:notnull
    {
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(KeyRules.Single<TElement,TKey>(InspectionSelector.Resolve(selector),comparer,policyId));
    }

    public InspectionElementOptions<T,TElement> Key<T1,T2>(Expression<Func<TElement,T1>> first,
        Expression<Func<TElement,T2>> second, IEqualityComparer<(T1,T2)>? comparer = null,
        string? policyId = null) where T1:notnull where T2:notnull
    {
        var a=InspectionSelector.Resolve(first);
        var b=InspectionSelector.Resolve(second);
        if(a.Equals(b))throw new ArgumentException("Composite key components must be distinct.",nameof(second));
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(KeyRules.Pair<TElement,T1,T2>(a,b,comparer,policyId));
    }

    /// <summary>このコレクションメンバーの要素に計算済みIdentityを設定します。</summary>
    /// <typeparam name="TKey">非nullのキー型。</typeparam>
    /// <param name="selector">安定した副作用のないキーセレクター。</param>
    /// <param name="comparer">キーの等価比較器。nullの場合は既定比較器。</param>
    /// <param name="policyId">比較ポリシーの明示的な識別子。</param>
    /// <returns>この要素の設定オブジェクト。</returns>
    /// <remarks>キーは一意でなければなりません。型単位のキー設定より優先し、表示書式は推論しません。</remarks>
    public InspectionElementOptions<T,TElement> KeyBy<TKey>(Func<TElement,TKey> selector,
        IEqualityComparer<TKey>? comparer = null, string? policyId = null) where TKey:notnull
    {
        ArgumentNullException.ThrowIfNull(selector);
        _ = InspectionIdentity.CreateTyped(comparer,policyId);
        return Set(new ComputedKeyRule<TElement,TKey>(selector,comparer??EqualityComparer<TKey>.Default,policyId));
    }

    private InspectionElementOptions<T,TElement> Set(IKeyRule<TElement> rule)
    {
        builder.Add(typeof(T),member,OptionAxis.Identity,rule);
        return this;
    }
}
