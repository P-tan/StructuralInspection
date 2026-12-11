using System.Collections.Immutable;

namespace StructuralInspection.Generated;

// Independent feasibility prototype: flat, non-null object rows in a
// positional, equal-length sequence. Type erasure is per column, not per value.
// The bound production plan supplies typed equality and scalar creation.
internal interface IProbeColumn
{
    PathSegment.Member Name { get; }
    bool Equal(int index);
    InspectionNode Node(int index,bool after);
}

internal sealed class ProbeColumn<TSource,TValue> : IProbeColumn
{
    private readonly GeneratedPlan<TValue> plan;
    private readonly DeferredInspectionList<TValue> left,right;
    public PathSegment.Member Name { get; }

    internal ProbeColumn(PathSegment.Member name,Func<TSource,TValue> getter,
        GeneratedPlan<TValue> plan,IReadOnlyList<TSource> before,IReadOnlyList<TSource> after)
    {
        Name=name;
        this.plan=plan;
        left=new(before.Count,i=>getter(before[i]));
        right=new(after.Count,i=>getter(after[i]));
    }

    public bool Equal(int index)
        => plan.ScalarEquals?.Invoke(left[index],right[index])
            ?? throw new NotSupportedException("Probe requires scalar members.");

    public InspectionNode Node(int index,bool after)
    {
        var node=plan.InspectNode((after?right:left)[index],new TraversalState(),Name);
        return node is InspectionNode.Scalar ? node
            : throw new NotSupportedException("Probe requires scalar members.");
    }
}

internal sealed class ProbeFlatComparison<TSource>
{
    private readonly IProbeColumn[] columns;
    private readonly int[] order;
    private readonly DeferredInspectionList<InspectionNode> leftNodes,rightNodes;
    private readonly InspectionPath sequencePath;
    private readonly object gate=new();
    private readonly List<Change> changes=[];
    private int nextRow,nextColumn;

    internal ProbeFlatComparison(GeneratedSchema<TSource> schema,
        IReadOnlyList<TSource> before,IReadOnlyList<TSource> after,
        PathSegment.Member sequenceMember,Type sequenceType,Type rootType,
        InspectionOptions? options=null)
    {
        if(before.Count!=after.Count)throw new ArgumentException("Probe requires equal lengths.");
        var bound=schema.BindProbeColumns(options??InspectionOptions.Empty);
        columns=bound.Select(m=>m.ProbeColumnFactory!(before,after)).ToArray();
        order=Enumerable.Range(0,columns.Length).OrderBy(i=>columns[i].Name.Id,StringComparer.Ordinal).ToArray();
        sequencePath=InspectionPath.Root.Append(sequenceMember);
        leftNodes=Rows(before.Count,false);
        rightNodes=Rows(after.Count,true);
        Before=Root(leftNodes);
        After=Root(rightNodes);

        InspectionNode Root(DeferredInspectionList<InspectionNode> rows)
            =>new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,
                [InspectionNode.Group.DeferredSequence(sequenceMember,rows.Count,i=>rows[i],sequenceType)],
                declaredType:rootType);
    }

    internal InspectionNode Before { get; }
    internal InspectionNode After { get; }

    // A row's children are independently lazy. Accessing a change in one
    // scalar member must not force sibling getter evaluation.
    private DeferredInspectionList<InspectionNode> Rows(int count,bool after)
        =>new(count,i=>InspectionNode.Group.DeferredObjectForProbe(new PathSegment.Index(i),
            columns.Select(c=>c.Name).ToImmutableArray(),
            j=>columns[j].Node(i,after),typeof(TSource)));

    private bool TryRead(int index,out Change value)
    {
        lock(gate)
        {
            if(index<changes.Count) { value=changes[index];return true; }
            while(nextRow<leftNodes.Count)
            {
                if(nextColumn==order.Length) {nextRow++;nextColumn=0;continue;}
                int column=order[nextColumn];
                if(!columns[column].Equal(nextRow))
                {
                    var b=(InspectionNode.Group)leftNodes[nextRow];
                    var a=(InspectionNode.Group)rightNodes[nextRow];
                    var path=sequencePath.Append(a.Segment).Append(columns[column].Name);
                    value=new Change.Modified(path,b.Children[column],a.Children[column]);
                    changes.Add(value);
                    nextColumn++;
                    return true;
                }
                nextColumn++;
            }
            value=null!;
            return false;
        }
    }

    internal IEnumerable<Change> Changes
    {
        get {for(int i=0;TryRead(i,out var value);i++)yield return value;}
    }
}
