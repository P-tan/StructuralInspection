using System.Collections.Immutable;

namespace StructuralInspection.Generated;

// Independent feasibility prototype: flat, non-null object rows in a
// positional, equal-length sequence. Type erasure is per column, not per value.
// The bound production plan supplies typed equality and scalar creation.
internal interface IProbeColumn
{
    PathSegment.Member Name { get; }
    bool Equal(int beforeIndex,int afterIndex);
    InspectionNode Node(int index,bool after);
}

internal interface IProbeTypedColumn<TValue>
{
    TValue Read(int index,bool after);
}

internal sealed class ProbeColumn<TSource,TValue> : IProbeColumn,IProbeTypedColumn<TValue>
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

    public TValue Read(int index,bool after) => (after?right:left)[index];

    public bool Equal(int beforeIndex,int afterIndex)
        => plan.ScalarEquals?.Invoke(left[beforeIndex],right[afterIndex])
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
                if(!columns[column].Equal(nextRow,nextRow))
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


// Fixture for a keyed sequence of non-null flat object rows. The key
// is a declared scalar member, so key indexing and value inspection
// use the very same typed cache. The comparer is supplied explicitly
// for the experiment and must match the existing configured schema.
internal sealed class ProbeKeyedFlatComparison<TSource,TKey> where TKey:notnull
{
    private sealed record Side(KeyedIndex<TKey,int> Index,ImmutableArray<PathSegment.Key> Keys);
    private sealed record MatchPlan(KeyedIndex<TKey,int>.Match[] Matches,Change.Reordered? Reorder);
    private readonly IProbeColumn[] columns;
    private readonly int[] order;
    private readonly ImmutableArray<PathSegment.Member> memberNames;
    private readonly DeferredInspectionList<InspectionNode> leftNodes,rightNodes;
    private readonly IEqualityComparer<TKey> comparer;
    private readonly Lazy<Side> left,right;
    private readonly Lazy<MatchPlan> matches;
    private readonly InspectionPath sequencePath;
    private readonly object gate=new();
    private readonly List<Change> changes=[];
    private int nextPair,nextColumn;
    private bool reorderEmitted;

    internal ProbeKeyedFlatComparison(GeneratedSchema<TSource> schema,
        IReadOnlyList<TSource> before,IReadOnlyList<TSource> after,
        PathSegment.Member sequenceMember,Type sequenceType,Type rootType,
        string keyMemberId,IEqualityComparer<TKey> comparer,string? policyId,
        InspectionOptions? options=null)
    {
        var bound=schema.BindProbeColumns(options??InspectionOptions.Empty);
        columns=bound.Select(m=>m.ProbeColumnFactory!(before,after)).ToArray();
        order=Enumerable.Range(0,columns.Length).OrderBy(i=>columns[i].Name.Id,StringComparer.Ordinal).ToArray();
        memberNames=columns.Select(c=>c.Name).ToImmutableArray();
        var key=columns.Single(c=>c.Name.Id==keyMemberId) as IProbeTypedColumn<TKey>
            ?? throw new ArgumentException("Key member type differs.");
        this.comparer=comparer;
        var policy=InspectionIdentity.CreateTyped(comparer,policyId);
        sequencePath=InspectionPath.Root.Append(sequenceMember);
        left=new(()=>BuildSide(before.Count,false));
        right=new(()=>BuildSide(after.Count,true));
        matches=new(BuildMatches);
        leftNodes=Rows(before.Count,false);
        rightNodes=Rows(after.Count,true);
        Before=Root(leftNodes,left);
        After=Root(rightNodes,right);

        Side BuildSide(int count,bool afterSide)
        {
            var index=KeyedIndex<TKey,int>.Create(Enumerable.Range(0,count),
                i=>key.Read(i,afterSide),comparer);
            var keys=Enumerable.Range(0,count).Select(i=>new PathSegment.Key(key.Read(i,afterSide),policy)).ToImmutableArray();
            return new(index,keys);
        }

        InspectionNode Root(DeferredInspectionList<InspectionNode> rows,Lazy<Side> side)
            =>InspectionNode.Group.DeferredObjectForProbe(PathSegment.Root.Instance,[sequenceMember],
                _=>InspectionNode.Group.DeferredKeyedSequenceForProbe(sequenceMember,side.Value.Keys,
                    policy,i=>rows[i],sequenceType),rootType);
    }

    internal InspectionNode Before { get; }
    internal InspectionNode After { get; }

    private DeferredInspectionList<InspectionNode> Rows(int count,bool after)
        =>new(count,i=>InspectionNode.Group.DeferredObjectForProbe(
            (after?right:left).Value.Keys[i],memberNames,
            j=>columns[j].Node(i,after),typeof(TSource)));

    private MatchPlan BuildMatches()
    {
        var b=left.Value;
        var a=right.Value;
        var pairs=b.Index.MatchWith(a.Index).ToArray();
        Change.Reordered? reorder=null;
        if(b.Index.HasRelativeReorder(a.Index))
        {
            var bs=b.Keys.ToDictionary(k=>(TKey)k.Value!,comparer);
            var @as=a.Keys.ToDictionary(k=>(TKey)k.Value!,comparer);
            reorder=new(sequencePath,b.Index.SurvivingKeys(a.Index).Select(k=>bs[k]).ToImmutableArray(),
                a.Index.SurvivingKeys(b.Index).Select(k=>@as[k]).ToImmutableArray());
        }
        return new(pairs,reorder);
    }

    private bool TryRead(int index,out Change value)
    {
        lock(gate)
        {
            if(index<changes.Count) {value=changes[index];return true;}
            var plan=matches.Value;
            while(nextPair<plan.Matches.Length)
            {
                var pair=plan.Matches[nextPair];
                if(pair.Before is null)
                {
                    var current=pair.After!.Value;
                    var node=rightNodes[current.Value];
                    value=new Change.Added(sequencePath.Append(node.Segment),node,current.Position);
                    changes.Add(value);nextPair++;return true;
                }
                if(pair.After is null)
                {
                    var old=pair.Before.Value;
                    var node=leftNodes[old.Value];
                    value=new Change.Removed(sequencePath.Append(node.Segment),node,old.Position);
                    changes.Add(value);nextPair++;return true;
                }
                if(nextColumn==order.Length) {nextPair++;nextColumn=0;continue;}
                var descriptor=columns[order[nextColumn]];
                int b=pair.Before.Value.Value,a=pair.After.Value.Value;
                if(!descriptor.Equal(b,a))
                {
                    var path=sequencePath.Append(right.Value.Keys[a]).Append(descriptor.Name);
                    value=new Change.Modified(path,descriptor.Node(b,false),descriptor.Node(a,true));
                    changes.Add(value);nextColumn++;return true;
                }
                nextColumn++;
            }
            if(!reorderEmitted && plan.Reorder is not null)
            {
                reorderEmitted=true;value=plan.Reorder;changes.Add(value);return true;
            }
            value=null!;return false;
        }
    }

    internal IEnumerable<Change> Changes
    {
        get {for(int i=0;TryRead(i,out var value);i++)yield return value;}
    }
}
