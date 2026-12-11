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
    private readonly DeferredInspectionList<InspectionNode> leftNodes,rightNodes;
    public PathSegment.Member Name { get; }

    internal ProbeColumn(PathSegment.Member name,Func<TSource,TValue> getter,
        GeneratedPlan<TValue> plan,IReadOnlyList<TSource> before,IReadOnlyList<TSource> after)
    {
        Name=name;
        this.plan=plan;
        left=new(before.Count,i=>getter(before[i]));
        right=new(after.Count,i=>getter(after[i]));
        leftNodes=new(before.Count,i=>CreateNode(left[i]));
        rightNodes=new(after.Count,i=>CreateNode(right[i]));
    }

    public bool Equal(int index)
        => plan.ScalarEquals?.Invoke(left[index],right[index])
            ?? throw new NotSupportedException("Probe requires scalar members.");

    public InspectionNode Node(int index,bool after)
        => (after?rightNodes:leftNodes)[index];

    private InspectionNode CreateNode(TValue value)
    {
        var node=plan.InspectNode(value,new TraversalState(),Name);
        return node is InspectionNode.Scalar ? node
            : throw new NotSupportedException("Probe requires scalar members.");
    }
}

internal sealed class ProbeFlatComparison<TSource>
{
    private readonly IProbeColumn[] columns;
    private readonly int[] order;
    private readonly ImmutableArray<PathSegment.Member> memberNames;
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
        memberNames=columns.Select(c=>c.Name).ToImmutableArray();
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
            memberNames,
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
                    // Materialize only the changed scalar nodes. The enclosing
                    // rows are created if the caller actually navigates them.
                    var descriptor=columns[column];
                    var path=sequencePath.Append(new PathSegment.Index(nextRow)).Append(descriptor.Name);
                    value=new Change.Modified(path,descriptor.Node(nextRow,false),descriptor.Node(nextRow,true));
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
