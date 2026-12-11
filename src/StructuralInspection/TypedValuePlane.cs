using System.Collections.Immutable;
using System.Globalization;

namespace StructuralInspection;

internal sealed record TypedRowMember<TSource>(PathSegment.Member Name,
    Func<bool> IsScalar, Func<IReadOnlyList<TSource>, ITypedColumn> CreateColumn);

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
    private readonly DeferredInspectionList<TValue> values;
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal TypedColumn(Func<TSource,TValue> getter,object plan,
        Func<TValue,TValue,bool?> equal,Func<TValue,InspectionNode> createNode,IReadOnlyList<TSource> rows)
    {
        this.plan=plan;
        this.equal=equal;
        values=new(rows.Count,i=>getter(rows[i]));
        nodes=new(rows.Count,i=>createNode(values[i]));
    }

    public bool? TryEqual(int index,ITypedColumn other,int otherIndex)
        => other is TypedColumn<TSource,TValue> typed && ReferenceEquals(plan,typed.plan)
            ? equal(values[index],typed.values[otherIndex]) : null;
    public InspectionNode Node(int index)=>nodes[index];
}

// Flat scalar positional rows can avoid materializing groups, alignment
// nodes and boxed scalar values when testing equality.
internal sealed class TypedRows<T> : ITypedRows
{
    private readonly IReadOnlyList<T> rows;
    private readonly TypedRowPlan<T> plan;
    private readonly TraversalState ancestry;
    private readonly TypedRowMember<T>[] members;
    private readonly ITypedColumn[] columns;
    private readonly int[] order;
    private readonly ImmutableArray<PathSegment.Member> names;
    private ImmutableArray<PathSegment.Key> keys;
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
        Func<object?,CultureInfo,string?>? formatter,IInspectionEquality? valuePolicy) where K:notnull
    {
        if(plan is null || plan.Members.Length==0 || plan.Members.Any(m=>!m.IsScalar())) return null;
        BclCollectionPolicies.Instance.RequireDefaultSequencePolicy(values);
        var rows=values as IReadOnlyList<T> ?? values.ToArray();
        var storage=new TypedRows<T>(rows,plan,ancestry);
        var policy=InspectionIdentity.CreateTyped(comparer,policyId);
        var identities=ImmutableArray.CreateBuilder<PathSegment.Key>(rows.Count);
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];
            if(row is null) throw new ArgumentException("A keyed sequence element cannot be null.");
            var value=key(row);
            ArgumentNullException.ThrowIfNull(value);
            identities.Add(new(value,policy,formatter,standard));
        }
        storage.keys=identities.MoveToImmutable();
        return InspectionNode.Group.DeferredKeyed(segment,GroupKind.KeyedSequence,storage.keys,policy,
            storage.Row,declaredType,valuePolicy,storage);
    }

    private PathSegment RowSegment(int index)=>keys.IsDefault ? new PathSegment.Index(index) : keys[index];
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


// Scalar sequences share the same comparison slot contract as flat rows,
// with one event per matched position and no member alignment.
internal sealed class TypedScalarSequence<T> : ITypedRows
{
    private readonly object plan;
    private readonly Func<T,T,bool?> equal;
    private readonly DeferredInspectionList<T> values;
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal TypedScalarSequence(IReadOnlyList<T> source,object plan,Func<T,T,bool?> equal,
        Func<T,int,InspectionNode> inspect)
    {
        this.plan=plan;
        this.equal=equal;
        values=new(source.Count,i=>source[i]);
        nodes=new(source.Count,i=>inspect(values[i],i));
    }

    internal InspectionNode Node(int index)=>nodes[index];

    public ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,
        Func<int,(int Before,int After)>? match=null)
        => match is null && other is TypedScalarSequence<T> typed && ReferenceEquals(plan,typed.plan)
            ? new ScalarComparison(this,typed,path,count) : null;

    private sealed class ScalarComparison : ITypedRowComparison
    {
        private readonly DeferredInspectionList<Change?> changes;
        internal ScalarComparison(TypedScalarSequence<T> before,TypedScalarSequence<T> after,
            InspectionPath path,int count)
        {
            changes=new(count,i=>
            {
                var same=before.equal(before.values[i],after.values[i])
                    ?? throw new InvalidOperationException("Inconsistent bound scalar plan.");
                return same ? null : new Change.Modified(path.Append(new PathSegment.Index(i)),before.Node(i),after.Node(i));
            });
        }
        public bool IsScalarElement=>true;
        public int MemberCount=>1;
        public bool SupportsRow(int index)=>index<changes.Count;
        public int MemberIndex(int orderedMember)=>throw new InvalidOperationException("Scalar elements have no member slot.");
        public Change? GetChange(int index,int orderedMember)=>changes[index];
    }
}
