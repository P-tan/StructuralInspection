using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace StructuralInspection.Generated;

/// <summary>生成コード専用の型付きスキーマFactory。直接利用は想定しません。</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedShapes
{
    /// <summary>生成専用。宣言メンバーの比較ID・表示・投影メタデータを構築します。</summary>
    /// <param name="id">比較用ID。</param>
    /// <param name="name">元の宣言名。</param>
    /// <param name="declaringType">宣言型。</param>
    /// <param name="label">既定の表示名関数。</param>
    /// <param name="projectionIgnore">既定の投影除外。</param>
    /// <param name="projectionFlatten">既定の昇格。</param>
    /// <param name="composeName">昇格時の名前連結。</param>
    /// <param name="separator">名前連結の区切り。</param>
    /// <param name="projectionAsList">既定の連番表示。</param>
    /// <param name="projectionOrder">既定の表示順。</param>
    public static PathSegment.Member Member(string id, string name, Type declaringType,
        Func<CultureInfo,string?>? label = null, bool projectionIgnore = false,
        bool projectionFlatten = false, bool composeName = false, string separator = ".",
        bool projectionAsList = false, int? projectionOrder = null)
        => new(id,name,declaringType,label,
            ProjectionDefaults(projectionIgnore,projectionFlatten,composeName,separator,projectionAsList,projectionOrder));

    /// <summary>生成専用。カルチャ依存の名前合成区切りを持つ宣言メンバーを構築します。</summary>
    public static PathSegment.Member MemberWithSeparator(string id, string name, Type declaringType,
        Func<CultureInfo,string?> separatorProvider, Func<CultureInfo,string?>? label = null,
        bool projectionIgnore = false, bool projectionFlatten = false, bool composeName = false,
        string separator = ".", bool projectionAsList = false, int? projectionOrder = null)
        => new(id,name,declaringType,label,
            ProjectionDefaults(projectionIgnore,projectionFlatten,composeName,separator,projectionAsList,projectionOrder,separatorProvider));

    internal static ProjectionOverride? ProjectionDefaults(bool ignore,bool flatten,bool composeName,
        string separator,bool asList,int? order,Func<CultureInfo,string?>? separatorProvider=null)
        => !ignore && !flatten && !asList && order is null ? null
            : new(Ignore:ignore ? true : null,Order:order,Flatten:flatten ? true : null,
                ComposeName:flatten ? composeName : null,Separator:flatten ? separator : null,
                Shape:asList ? ProjectionShape.AsList : null,SeparatorProvider:flatten ? separatorProvider : null);

    private static GeneratedPlan<C> Collection<C>(
        Func<C,TraversalState,PathSegment,InspectionNode> inspectV3,
        Func<C,C,InspectionPath,TraversalState,TraversalState,IEnumerable<Change>> diffV3)
    {
        bool track=!typeof(C).IsValueType;
        InspectionNode InspectNode(C value, TraversalState state, PathSegment segment)
        {
            if (value is null) return InspectionNode.Scalar.Create(segment, value);
            state.Enter(value, track);
            try { return inspectV3!(value, state.ForkForChild(), segment); }
            finally { state.Exit(value, track); }
        }
        IEnumerable<Change> DiffNodes(C a, C b, InspectionPath path, TraversalState bs, TraversalState as_)
        {
            if (track && ReferenceEquals(a, b)) yield break;
            if (a is null || b is null)
            {
                if (a is not null || b is not null)
                {
                    var segment = path.LastSegment ?? PathSegment.Root.Instance;
                    yield return new Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
                }
                yield break;
            }
            bs.Enter(a, track);
            try
            {
                as_.Enter(b, track);
                try { foreach (var change in diffV3!(a, b, path, bs, as_)) yield return change; }
                finally { as_.Exit(b, track); }
            }
            finally { bs.Exit(a, track); }
        }
        return new(InspectNode,DiffNodes);
    }

    /// <summary>生成専用。Flags enumの構造スキーマを作成します。</summary>
    /// <typeparam name="T">enum型。</typeparam>
    /// <param name="bits">幅を正規化したビットへの変換。</param>
    /// <param name="fromBits">ビットからenumへの変換。</param>
    /// <param name="formatter">既定の表示書式。</param>
    public static GeneratedSchema<T> Flags<T>(Func<T,ulong> bits, Func<ulong,T> fromBits,
        Func<object?,CultureInfo,string?>? formatter) where T:struct,Enum
        => GeneratedSchema<T>.FromBinder((_,_)=>new(
            (v,_,s)=>InspectionRuntime.InspectFlagsV3(bits(v),fromBits,formatter,s),
            (a,b,p,_,_)=>InspectionRuntime.DiffFlagsV3(bits(a),bits(b),fromBits,formatter,p)));

    /// <summary>生成専用。Nullableの構造スキーマを作成します。</summary>
    /// <typeparam name="T">値型。</typeparam>
    /// <param name="schema">非null値のスキーマ。</param>
    public static GeneratedSchema<T?> Nullable<T>(Func<GeneratedSchema<T>> schema) where T:struct
        => GeneratedSchema<T?>.FromBinder((context,address)=>
        {
            var plan=schema().Bind(context,default);
            InspectionNode InspectNode(T? v, TraversalState state, PathSegment segment)
                => v.HasValue ? plan.InspectNode(v.Value, state, segment) : InspectionNode.Scalar.Create(segment, v);
            IEnumerable<Change> DiffNodes(T? a, T? b, InspectionPath path, TraversalState bs, TraversalState as_)
            {
                if (a.HasValue && b.HasValue)
                {
                    foreach (var change in plan.DiffNodes(a.Value, b.Value, path, bs, as_)) yield return change;
                }
                else if (a.HasValue != b.HasValue)
                {
                    var segment = path.LastSegment ?? PathSegment.Root.Instance;
                    yield return new Change.Modified(path, InspectNode(a, bs, segment), InspectNode(b, as_, segment));
                }
            }
            return new(InspectNode,DiffNodes);
        });

    private sealed class SequenceFactory<C,T>(Func<C,IReadOnlyCollection<T>> convert,GeneratedPlan<T> item,
        Type? declaredKeyType,Func<object?,CultureInfo,string?>? declaredKeyFormatter)
        : IKeyPlanFactory<T,GeneratedPlan<C>>
    {
        public GeneratedPlan<C> Positional()=>Collection<C>(
            (v,s,segment)=>
            {
                var values=convert(v);
                if (s.Deferred && TypedRows<T>.TryCreate(item.RowPlan?.Invoke(),values,s,segment,typeof(C)) is {} optimized)
                    return optimized;
                return InspectionRuntime.InspectSequenceV3(BclCollectionPolicies.Instance,values,segment,typeof(C),
                    (x,p)=>item.InspectNode(x,s.ForkForChild(),p),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,s.Deferred,
                    item.IsScalar?.Invoke()==true ? item.ScalarEquals : null,item);
            },
            (a,b,p,bs,as_)=>InspectionRuntime.DiffSequenceV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,typeof(C),
                (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy));
        public GeneratedPlan<C> Keyed<K>(Func<T,K> key,IEqualityComparer<K> comparer,string? policyId,
            Func<object?,CultureInfo,string?>? standardFormatter,MemberInfo? directMember=null) where K:notnull
        {
            if(declaredKeyFormatter is not null&&declaredKeyType!=typeof(K))
                throw new InvalidOperationException("Collection key formatter requires the exact configured key domain.");
            return KeyedFormatted(key,comparer,policyId,standardFormatter,declaredKeyFormatter,directMember);
        }
        internal GeneratedPlan<C> KeyedFormatted<K>(Func<T,K> key,IEqualityComparer<K> comparer,string? policyId,
            Func<object?,CultureInfo,string?>? keyFormatter,Func<object?,CultureInfo,string?>? customKeyFormatter,
            MemberInfo? directMember=null,Func<T,K>? declaredGetter=null) where K:notnull
            =>Collection<C>(
                (v,s,segment)=>
                {
                    var values=convert(v);
                    if(s.Deferred && TypedRows<T>.TryCreateKeyed(item.RowPlan?.Invoke(),values,s,segment,typeof(C),key,
                        comparer,policyId,keyFormatter,customKeyFormatter,item.ExplicitScalarPolicy,directMember,declaredGetter) is {} optimized) return optimized;
                    return InspectionRuntime.InspectConfiguredKeyedSequenceV3(BclCollectionPolicies.Instance,values,segment,typeof(C),key,comparer,policyId,
                        (x,q)=>item.InspectNode(x,s.ForkForChild(),q),keyFormatter,customKeyFormatter,item.ExplicitScalarPolicy,s.Deferred);
                },
                (a,b,p,bs,as_)=>InspectionRuntime.DiffConfiguredKeyedSequenceV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,key,comparer,policyId,
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),keyFormatter,customKeyFormatter));
    }

    /// <summary>生成専用。位置照合のシーケンススキーマを作成します。</summary>
    /// <typeparam name="C">コレクションの宣言型。</typeparam>
    /// <typeparam name="T">要素の宣言型。</typeparam>
    /// <param name="convert">読み取り専用コレクションへの変換。</param>
    /// <param name="schema">要素スキーマ。</param>
    public static GeneratedSchema<C> Sequence<C,T>(Func<C,IReadOnlyCollection<T>> convert,
        Func<GeneratedSchema<T>> schema)
        => SequenceCore(convert,schema,static factory=>factory.Positional());

    /// <summary>生成専用。キー照合のシーケンススキーマを作成します。</summary>
    /// <typeparam name="C">コレクションの宣言型。</typeparam>
    /// <typeparam name="T">要素の宣言型。</typeparam>
    /// <typeparam name="K">非nullのキー型。</typeparam>
    /// <param name="convert">読み取り専用コレクションへの変換。</param>
    /// <param name="schema">要素スキーマ。</param>
    /// <param name="key">安定した一意キーの取得関数。</param>
    /// <param name="keyFormatter">型固有のキー表示書式。</param>
    /// <param name="customKeyFormatter">属性由来のキー表示書式。</param>
    public static GeneratedSchema<C> KeyedSequence<C,T,K>(Func<C,IReadOnlyCollection<T>> convert,
        Func<GeneratedSchema<T>> schema,Func<T,K> key,
        Func<object?,CultureInfo,string?>? keyFormatter=null,
        Func<object?,CultureInfo,string?>? customKeyFormatter=null) where K:notnull
        =>SequenceCore(convert,schema,factory=>factory.KeyedFormatted(v=>
        {
            if(v is null)throw new ArgumentException("A keyed sequence element cannot be null.");
            return key(v);
        },EqualityComparer<K>.Default,null,keyFormatter,customKeyFormatter,declaredGetter:key),typeof(K),customKeyFormatter);

    private static GeneratedSchema<C> SequenceCore<C,T>(Func<C,IReadOnlyCollection<T>> convert,
        Func<GeneratedSchema<T>> schema,Func<SequenceFactory<C,T>,GeneratedPlan<C>> defaultPlan,
        Type? declaredKeyType=null,Func<object?,CultureInfo,string?>? declaredKeyFormatter=null)
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var descriptor=schema();
            var item=descriptor.Bind(context,default);
            var factory=new SequenceFactory<C,T>(convert,item,declaredKeyType,declaredKeyFormatter);
            var rule=context.Rule(typeof(T),address,OptionAxis.Identity);
            return rule is null?defaultPlan(factory):
                rule is IKeyRule<T> typed?typed.Bind(descriptor.KeyAccessors(),factory):
                throw new InvalidOperationException("Sequence identity rule has an incompatible element domain.");
        });

    /// <summary>生成専用。辞書のスキーマを構築します。</summary>
    /// <typeparam name="C">辞書の宣言型。</typeparam>
    /// <typeparam name="K">非nullのキー型。</typeparam>
    /// <typeparam name="V">値の宣言型。</typeparam>
    /// <param name="convert">読み取り専用辞書への変換。</param>
    /// <param name="schema">値スキーマ。</param>
    /// <param name="formatter">型固有のキー表示書式。</param>
    /// <param name="customFormatter">属性由来のキー表示書式。</param>
    public static GeneratedSchema<C> Map<C,K,V>(Func<C,IReadOnlyDictionary<K,V>> convert,
        Func<GeneratedSchema<V>> schema,Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? customFormatter) where K:notnull
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var item=schema().Bind(context,default);
            return Collection<C>(
                (v,s,segment)=>InspectionRuntime.InspectMapV3(BclCollectionPolicies.Instance,convert(v),segment,typeof(C),(x,q)=>item.InspectNode(x,s.ForkForChild(),q),
                    item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,formatter,customFormatter,s.Deferred),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffMapV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,typeof(C),
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.UsesNativeScalarEquality,item.ExplicitScalarPolicy,formatter,customFormatter));
        });

    /// <summary>生成専用。集合のスキーマを構築します。</summary>
    /// <typeparam name="C">集合の宣言型。</typeparam>
    /// <typeparam name="T">要素の宣言型。</typeparam>
    /// <param name="convert">読み取り専用集合への変換。</param>
    /// <param name="schema">要素スキーマ。</param>
    /// <param name="formatter">型固有の表示書式。</param>
    /// <param name="customFormatter">属性由来の表示書式。</param>
    public static GeneratedSchema<C> Set<C,T>(Func<C,IReadOnlySet<T>> convert,
        Func<GeneratedSchema<T>> schema,Func<object?,CultureInfo,string?>? formatter,
        Func<object?,CultureInfo,string?>? customFormatter)
        =>GeneratedSchema<C>.FromBinder((context,address)=>
        {
            var item=schema().Bind(context,default);
            return Collection<C>(
                (v,s,segment)=>InspectionRuntime.InspectSetV3(BclCollectionPolicies.Instance,convert(v),segment,typeof(C),(x,q)=>item.InspectNode(x,s.ForkForChild(),q),
                    item.ExplicitScalarPolicy,formatter,customFormatter,s.Deferred),
                (a,b,p,bs,as_)=>InspectionRuntime.DiffSetV3(BclCollectionPolicies.Instance,convert(a),convert(b),p,typeof(C),
                    (x,q)=>item.InspectNode(x,bs,q),(x,q)=>item.InspectNode(x,as_,q),
                    (x,y,q)=>item.DiffNodes(x,y,q,bs,as_),item.ExplicitScalarPolicy,formatter,customFormatter));
        });

}
