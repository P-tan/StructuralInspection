using System.Collections.Immutable;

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

internal interface ITypedRows
{
    ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count);
}

internal interface ITypedRowComparison
{
    int MemberCount { get; }
    bool SupportsRow(int index);
    int MemberIndex(int orderedMember);
    Change? GetChange(int index,int orderedMember);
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
        if(plan is null || plan.Members.Length==0 || plan.Members.Any(m=>!m.IsScalar()) ||
            values is not IReadOnlyList<T> rows) return null;
        var policies=BclCollectionPolicies.Instance;
        if(policies.SequenceKind(values)!=GroupKind.Sequence ||
            !ReferenceEquals(policies.SequencePolicy(values),EqualityComparer<T>.Default)) return null;
        var storage=new TypedRows<T>(rows,plan,ancestry);
        return InspectionNode.Group.DeferredSequence(segment,rows.Count,storage.Row,declaredType,typedRows:storage);
    }

    private bool Valid(T row)=>row is not null && ancestry.CanEnter(row,TrackReference);

    private InspectionNode Row(int index)
    {
        var value=rows[index];
        var segment=new PathSegment.Index(index);
        if(!Valid(value)) return plan.InspectNode(value,ancestry.ForkForChild(),segment);
        return InspectionNode.Group.DeferredObject(segment,names,
            column=>columns[column].Node(index),typeof(T));
    }

    public ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count)
        => other is TypedRows<T> typed && ReferenceEquals(members,typed.members)
            ? new RowComparison(this,typed,path,count) : null;

    private sealed class RowComparison : ITypedRowComparison
    {
        private readonly TypedRows<T> before,after;
        private readonly int count;
        private readonly DeferredInspectionList<Change?>[] changes;

        internal RowComparison(TypedRows<T> before,TypedRows<T> after,InspectionPath path,int count)
        {
            this.before=before;
            this.after=after;
            this.count=count;
            changes=before.order.Select(column=>new DeferredInspectionList<Change?>(count,index=>
            {
                var left=before.columns[column];
                var right=after.columns[column];
                var equal=left.TryEqual(index,right,index)
                    ?? throw new InvalidOperationException("Inconsistent bound scalar plans.");
                return equal ? null : new Change.Modified(path.Append(new PathSegment.Index(index))
                    .Append(after.members[column].Name),left.Node(index),right.Node(index));
            })).ToArray();
        }

        public int MemberCount=>changes.Length;
        public int MemberIndex(int orderedMember)=>before.order[orderedMember];
        public bool SupportsRow(int index)=>index<count && before.Valid(before.rows[index]) && after.Valid(after.rows[index]);
        public Change? GetChange(int index,int orderedMember)=>changes[orderedMember][index];
    }
}
