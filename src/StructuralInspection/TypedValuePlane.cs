using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;

namespace StructuralInspection;

internal sealed record TypedRowMember<TSource>(PathSegment.Member Name,
    Func<bool> IsScalar, Func<IReadOnlyList<TSource>, ITypedColumn> CreateColumn,
    Delegate? Getter = null);

internal sealed record TypedRowPlan<TSource>(
    Func<TSource, TraversalState, PathSegment, InspectionNode> InspectNode,
    TypedRowMember<TSource>[] Members);

// A typed single-side value cache owned by the inspection tree. The scalar
// node is a lazy view of the same slot, not a separate evaluation.
internal interface ITypedColumn
{
    bool? TryEqual(int index,ITypedColumn other,int otherIndex);
    InspectionNode Node(int index);
}

internal sealed class TypedColumn<TSource,TValue> : ITypedColumn
{
    private readonly object plan;
    private readonly Func<TValue,TValue,bool?> equal;
    private IReadOnlyList<TValue> values;
    internal Func<TSource,TValue> Getter { get; }
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal TypedColumn(Func<TSource,TValue> getter,object plan,
        Func<TValue,TValue,bool?> equal,Func<TValue,InspectionNode> createNode,IReadOnlyList<TSource> rows)
    {
        this.plan=plan;
        this.equal=equal;
        Getter=getter;
        values=new DeferredInspectionList<TValue>(rows.Count,i=>getter(rows[i]));
        nodes=new(rows.Count,i=>createNode(values[i]));
    }

    public bool? TryEqual(int index,ITypedColumn other,int otherIndex)
        => other is TypedColumn<TSource,TValue> typed && ReferenceEquals(plan,typed.plan)
            ? equal(values[index],typed.values[otherIndex]) : null;
    public InspectionNode Node(int index)=>nodes[index];

    // Only called during construction, before this column is published. The
    // validated index already stores the original value at every source slot.
    internal void UseValidatedKeys(IReadOnlyList<TValue> keys)=>values=keys;
}

// Flat scalar positional rows can avoid materializing groups, alignment
// nodes and boxed scalar values when testing equality.
internal sealed class TypedRows<T> : ITypedRows,IElementSlots<T>
{
    private readonly IReadOnlyList<T> rows;
    private readonly TypedRowPlan<T> plan;
    private readonly TraversalState ancestry;
    private readonly TypedRowMember<T>[] members;
    private readonly ITypedColumn[] columns;
    private readonly int[] order;
    private readonly ImmutableArray<PathSegment.Member> names;
    private IKeySlots? keys;
    private static readonly bool TrackReference=!typeof(T).IsValueType;

    private TypedRows(IReadOnlyList<T> rows,TypedRowPlan<T> plan,TraversalState ancestry)
    {
        this.rows=rows;
        this.plan=plan;
        this.ancestry=ancestry;
        members=plan.Members;
        columns=members.Select(m=>m.CreateColumn(rows)).ToArray();
        order=Enumerable.Range(0,members.Length).OrderBy(i=>members[i].Name.Id,StringComparer.Ordinal).ToArray();
        names=members.Select(m=>m.Name).ToImmutableArray();
    }

    internal static InspectionNode.Group? TryCreate(TypedRowPlan<T>? plan,IReadOnlyCollection<T> values,
        TraversalState ancestry,PathSegment segment,Type declaredType)
    {
        if(plan is null || plan.Members.Length==0 || plan.Members.Any(m=>!m.IsScalar())) return null;
        var policies=BclCollectionPolicies.Instance;
        if(policies.SequenceKind(values)!=GroupKind.Sequence ||
            !ReferenceEquals(policies.SequencePolicy(values),EqualityComparer<T>.Default)) return null;
        var rows=values as IReadOnlyList<T> ?? values.ToArray();
        var storage=new TypedRows<T>(rows,plan,ancestry);
        return InspectionNode.Group.DeferredSequence(segment,rows.Count,storage.Row,declaredType,typedRows:storage);
    }

    internal static InspectionNode.Group? TryCreateKeyed<K>(TypedRowPlan<T>? plan,IEnumerable<T> values,
        TraversalState ancestry,PathSegment segment,Type declaredType,Func<T,K> key,
        IEqualityComparer<K> comparer,string? policyId,Func<object?,CultureInfo,string?>? standard,
        Func<object?,CultureInfo,string?>? formatter,IInspectionEquality? valuePolicy,
        MemberInfo? directMember=null,Func<T,K>? declaredGetter=null) where K:notnull
    {
        if(plan is null || plan.Members.Length==0 || plan.Members.Any(m=>!m.IsScalar())) return null;
        BclCollectionPolicies.Instance.RequireDefaultSequencePolicy(values);
        var rows=values as IReadOnlyList<T> ?? values.ToArray();
        var storage=new TypedRows<T>(rows,plan,ancestry);
        var policy=InspectionIdentity.CreateTyped(comparer,policyId);
        TypedColumn<T,K>? sharedKey=null;
        if(directMember is not null)
        {
            int slot=Array.FindIndex(storage.members,m=>m.Name.DeclaringType==directMember.DeclaringType &&
                StringComparer.Ordinal.Equals(m.Name.OriginalName,directMember.Name));
            if(slot>=0) sharedKey=storage.columns[slot] as TypedColumn<T,K>;
        }
        else if(declaredGetter is not null)
        {
            int slot=Array.FindIndex(storage.members,m=>Equals(m.Getter,declaredGetter));
            if(slot>=0) sharedKey=storage.columns[slot] as TypedColumn<T,K>;
        }
        K ReadKey(int i)
        {
            var row=rows[i];
            if(row is null)throw new ArgumentException("A keyed sequence element cannot be null.");
            var value=sharedKey is null?key(row):sharedKey.Getter(row);
            ArgumentNullException.ThrowIfNull(value);
            return value;
        }
        var slots=new TypedKeySlots<K>(rows.Count,ReadKey,comparer,policy,formatter,standard);
        sharedKey?.UseValidatedKeys(slots.Values);
        storage.keys=slots;
        return InspectionNode.Group.DeferredKeyed(segment,storage.keys,
            storage.Row,declaredType,valuePolicy,storage);
    }

    public T GetElement(int slot)=>rows[slot];

    private PathSegment RowSegment(int index)=>keys is null ? new PathSegment.Index(index) : keys.KeyAt(index);
    private bool Valid(T row)=>row is not null && ancestry.CanEnter(row,TrackReference);

    private InspectionNode Row(int index)
    {
        var value=rows[index];
        var segment=RowSegment(index);
        if(!Valid(value)) return plan.InspectNode(value,ancestry.ForkForChild(),segment);
        return InspectionNode.Group.DeferredObject(segment,names,
            column=>columns[column].Node(index),typeof(T));
    }

    public ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,
        Func<int,(int Before,int After)>? match=null)
        => other is TypedRows<T> typed && ReferenceEquals(members,typed.members)
            ? new RowComparison(this,typed,path,count,match) : null;

    private sealed class RowComparison : ITypedRowComparison
    {
        private readonly TypedRows<T> before,after;
        private readonly int count;
        private readonly Func<int,(int Before,int After)>? match;
        private readonly DeferredInspectionList<Change?>[] changes;

        internal RowComparison(TypedRows<T> before,TypedRows<T> after,InspectionPath path,int count,
            Func<int,(int Before,int After)>? match)
        {
            this.before=before;
            this.after=after;
            this.count=count;
            this.match=match;
            changes=before.order.Select(column=>new DeferredInspectionList<Change?>(count,index=>
            {
                var left=before.columns[column];
                var right=after.columns[column];
                var (b,a)=Pair(index);
                var equal=left.TryEqual(b,right,a)
                    ?? throw new InvalidOperationException("Inconsistent bound scalar plans.");
                return equal ? null : new Change.Modified(path.Append(after.RowSegment(a))
                    .Append(after.members[column].Name),left.Node(b),right.Node(a));
            })).ToArray();
        }

        public int MemberCount=>changes.Length;
        public int MemberIndex(int orderedMember)=>before.order[orderedMember];
        private (int Before,int After) Pair(int index)=>match?.Invoke(index) ?? (index,index);
        public bool SupportsRow(int index)
        {
            if(index>=count)return false;
            var (b,a)=Pair(index);
            return b>=0 && a>=0 && before.Valid(before.rows[b]) && after.Valid(after.rows[a]);
        }
        public Change? GetChange(int index,int orderedMember)=>changes[orderedMember][index];
    }
}
