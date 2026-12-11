using System.Diagnostics;
using StructuralInspection;
using StructuralInspection.Generated;

Console.WriteLine("Runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
Console.WriteLine("OS: " + System.Runtime.InteropServices.RuntimeInformation.OSDescription);
Console.WriteLine("CPUs: " + Environment.ProcessorCount);
Console.WriteLine("| N | Scenario | Operation | Median us | B/op | Getter calls/op | Result |");
Console.WriteLine("|---:|---|---|---:|---:|---:|---:|");

foreach (int n in new[] { 1024, 8192 })
foreach (string scenario in new[] { "none", "first", "last", "all" })
{
    var before = new BenchRoot(Enumerable.Range(0,n).Select(i=>new BenchPeak(i)).ToArray());
    var after = new BenchRoot(Enumerable.Range(0,n).Select(i=>new BenchPeak(
        scenario=="all" || scenario=="first" && i==0 || scenario=="last" && i==n-1 ? -i-1 : i)).ToArray());
    var builder = new BenchDeferredFactory();
    SnapshotComparison.DeferredComparisonProbe LazyCompare()
        => SnapshotComparison.CompareDeferredForProbe(builder.Build(before),builder.Build(after));

    var expected = before.Diff(after).ToArray();
    var eager = before.Compare(after);
    var cached = LazyCompare();
    if (!expected.SequenceEqual(eager.Changes) || !expected.SequenceEqual(cached.Changes) ||
        !expected.SequenceEqual(cached.Materialize().Changes))
        throw new InvalidOperationException("Semantic mismatch.");
    TypedComparisonProbe TypedCompare()=>new(before,after);
    var typedCached=TypedCompare();
    BenchCounter.Reads=0;
    if(!expected.SequenceEqual(typedCached.Changes) ||
       !expected.SequenceEqual(typedCached.Changes) ||
       !eager.Before.Equals(typedCached.Before) || !eager.After.Equals(typedCached.After) ||
       BenchCounter.Reads!=2*n)
        throw new InvalidOperationException("Typed cache semantic or evaluation mismatch.");
    ProbeFlatComparison<BenchPeak> GenericCompare()=>new(builder.Schema,before.Peaks,after.Peaks,
        new PathSegment.Member("Peaks","Peaks",typeof(BenchRoot)),
        typeof(IReadOnlyList<BenchPeak>),typeof(BenchRoot));
    var genericCached=GenericCompare();
    BenchCounter.Reads=0;
    if(!expected.SequenceEqual(genericCached.Changes) ||
       !eager.Before.Equals(genericCached.Before) || !eager.After.Equals(genericCached.After) ||
       BenchCounter.Reads!=2*n)
        throw new InvalidOperationException("Generic bound column mismatch.");
    var generatedStorage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",
        System.Reflection.BindingFlags.NonPublic)!;
    var actualSchema=(GeneratedSchema<BenchRoot>)generatedStorage.GetFields(
        System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)
        .Single(f=>f.FieldType==typeof(GeneratedSchema<BenchRoot>)).GetValue(null)!;
    SnapshotComparison.DeferredComparisonProbe IntegratedCompare()=>SnapshotComparison.CompareDeferredForProbe(
        actualSchema.InspectDeferredForProbe(before),actualSchema.InspectDeferredForProbe(after));
    var integratedCached=IntegratedCompare();
    BenchCounter.Reads=0;
    if(!expected.SequenceEqual(integratedCached.Changes) ||
       !eager.Before.Equals(integratedCached.Before) || !eager.After.Equals(integratedCached.After) ||
       BenchCounter.Reads!=2*n)
        throw new InvalidOperationException("Integrated generated comparison mismatch.");
    SnapshotComparison.DeferredComparisonProbe ReflectionCompare()=>SnapshotComparison.CompareDeferredForProbe(
        ReflectionInspection.InspectDeferredForProbe(before),ReflectionInspection.InspectDeferredForProbe(after));
    var reflectionCached=ReflectionCompare();
    BenchCounter.Reads=0;
    if(!expected.SequenceEqual(reflectionCached.Changes) ||
       !eager.Before.Equals(reflectionCached.Before) || !eager.After.Equals(reflectionCached.After) ||
       BenchCounter.Reads!=2*n)
        throw new InvalidOperationException("Integrated reflection comparison mismatch.");
    var leftCached = builder.Build(before);
    _ = leftCached.GetHashCode();

    Report("Eager Inspect",()=> { var x=before.Inspect(); GC.KeepAlive(x); return 1; });
    Report("Lazy Inspect init",()=> { var x=builder.Build(before); GC.KeepAlive(x); return 1; });
    Report("Lazy Inspect first",()=> First(builder.Build(before)));
    Report("Lazy Inspect all",()=> builder.Build(before).EnumerateScalars().Count());
    Report("Lazy Inspect cached all",()=> leftCached.EnumerateScalars().Count());
    Report("Direct Diff Any",()=>before.Diff(after).Any()?1:0);
    Report("Lazy Compare Any",()=>LazyCompare().Changes.Any()?1:0);
    Report("Direct Diff all",()=>before.Diff(after).Count());
    Report("Eager Compare all",()=>before.Compare(after).Changes.Count);
    Report("Lazy Compare all",()=>LazyCompare().Changes.Count());
    Report("Lazy Compare cached all",()=>cached.Changes.Count());
    Report("Lazy Compare cached Any",()=>cached.Changes.Any()?1:0);
    Report("Typed Compare Any",()=>TypedCompare().Changes.Any()?1:0);
    Report("Typed Compare all",()=>TypedCompare().Changes.Count());
    Report("Typed Compare cached all",()=>typedCached.Changes.Count());
    Report("Typed Compare cached Any",()=>typedCached.Changes.Any()?1:0);
    Report("Generic Compare Any",()=>GenericCompare().Changes.Any()?1:0);
    Report("Generic Compare all",()=>GenericCompare().Changes.Count());
    Report("Generic Compare cached all",()=>genericCached.Changes.Count());
    Report("Integrated Compare Any",()=>IntegratedCompare().Changes.Any()?1:0);
    Report("Integrated Compare all",()=>IntegratedCompare().Changes.Count());
    Report("Integrated Compare cached all",()=>integratedCached.Changes.Count());
    Report("Reflection Direct Diff Any",()=>ReflectionInspection.Diff(before,after).Any()?1:0);
    Report("Reflection Direct Diff all",()=>ReflectionInspection.Diff(before,after).Count());
    Report("Reflection Integrated Compare Any",()=>ReflectionCompare().Changes.Any()?1:0);
    Report("Reflection Integrated Compare all",()=>ReflectionCompare().Changes.Count());
    Report("Reflection Integrated Compare cached all",()=>reflectionCached.Changes.Count());
    Report("Integrated Compare cached foreach",()=>Consume(integratedCached.Changes));
    Report("Reflection Integrated Compare cached foreach",()=>Consume(reflectionCached.Changes));
    if (n == 8192)
    {
        Retained("Eager Compare",()=>before.Compare(after));
        Retained("Integrated Compare init",()=>IntegratedCompare());
        Retained("Integrated Compare first",()=>
        {
            var result=IntegratedCompare();
            _=result.Changes.Any();
            return result;
        });
        Retained("Integrated Compare all",()=>
        {
            var result=IntegratedCompare();
            _=Consume(result.Changes);
            return result;
        });
        Retained("Reflection Integrated Compare all",()=>
        {
            var result=ReflectionCompare();
            _=Consume(result.Changes);
            return result;
        });
    }

    void Retained(string operation, Func<object> create)
    {
        // Approximate incremental live managed bytes: inputs/fixture plans
        // already live, results retained through the second collection.
        // Not a deterministic test or a memory-profiler measurement.
        GC.KeepAlive(create());
        var results = new object[8];
        long baseline = GC.GetTotalMemory(true);
        for (int i=0;i<results.Length;i++) results[i]=create();
        long end = GC.GetTotalMemory(true);
        GC.KeepAlive(results);
        Console.WriteLine(FormattableString.Invariant(
            $"Retained estimate | {n} | {scenario} | {operation} | {(end-baseline)/(double)results.Length:F0} B/result |"));
    }

    void Report(string operation, Func<int> action)
    {
        for(int i=0;i<8;i++) _=action();
        int iterations=1;
        while(iterations<2048)
        {
            long start=Stopwatch.GetTimestamp();
            for(int i=0;i<iterations;i++) _=action();
            if(Stopwatch.GetElapsedTime(start).TotalMilliseconds>=15) break;
            iterations*=2;
        }
        var samples=new (double Us,double Bytes,double Calls,int Result)[7];
        for(int i=0;i<samples.Length;i++)
        {
            BenchCounter.Reads=0;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            long start=Stopwatch.GetTimestamp();
            int result=0;
            for(int j=0;j<iterations;j++)result=action();
            samples[i]=(Stopwatch.GetElapsedTime(start).TotalMicroseconds/iterations,
                (GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)iterations,
                BenchCounter.Reads/(double)iterations,result);
        }
        Console.WriteLine(FormattableString.Invariant(
            $"| {n} | {scenario} | {operation} | {samples.Select(s=>s.Us).Order().ElementAt(3):F3} | {samples.Select(s=>s.Bytes).Order().ElementAt(3):F0} | {samples[0].Calls:F0} | {samples[0].Result} |"));
    }
}

[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
static int Consume(IEnumerable<Change> changes)
{
    int count = 0;
    foreach (var change in changes)
    {
        GC.KeepAlive(change);
        count++;
    }
    return count;
}

static int First(InspectionNode.Group root)
{
    var group=(InspectionNode.Group)root.Children[0];
    var item=(InspectionNode.Group)group.Children[0];
    return ((InspectionNode.Scalar)item.Children[0]).Value is double ? 1 : 0;
}

[GenerateInspection]
public sealed record BenchRoot(IReadOnlyList<BenchPeak> Peaks);

public sealed class BenchPeak(double area)
{
    public double Area
    {
        get
        {
            BenchCounter.Reads++;
            return area;
        }
    }
}
internal static class BenchCounter
{
    internal static long Reads;
}

internal sealed class BenchDeferredFactory
{
    internal GeneratedSchema<BenchPeak> Schema { get; } =
        GeneratedSchema<BenchPeak>.Object(
            GeneratedMember<BenchPeak>.Create(
                new PathSegment.Member("Area","Area",typeof(BenchPeak)),
                static p=>p.Area,static ()=>GeneratedSchema<double>.Scalar(null,null,null)));

    private GeneratedPlan<BenchPeak>? plan;
    internal InspectionNode.Group Build(BenchRoot root)
    {
        plan ??= Schema.Bind(new GeneratedPlanContext(InspectionOptions.Empty),default);
        var group=InspectionNode.Group.DeferredSequence(
            new PathSegment.Member("Peaks","Peaks",typeof(BenchRoot)),
            root.Peaks.Count,i=>plan!.InspectNode(root.Peaks[i],new TraversalState(),new PathSegment.Index(i)),
            typeof(IReadOnlyList<BenchPeak>));
        return new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,
            [group],declaredType:typeof(BenchRoot));
    }
}

// Fixture-specific typed value plane. No alignment/node construction for
// equal values; nodes for changed values are the same instances exposed
// by Before/After. Cursor is an integer, not a retained IEnumerator.
internal sealed class TypedComparisonProbe
{
    private static readonly PathSegment.Member Peaks = new("Peaks","Peaks",typeof(BenchRoot));
    private static readonly PathSegment.Member Area = new("Area","Area",typeof(BenchPeak));
    private readonly DeferredInspectionList<double> left,right;
    private readonly DeferredInspectionList<InspectionNode> leftNodes,rightNodes;
    private readonly object gate=new();
    private readonly List<Change> changes=[];
    private int next;

    internal TypedComparisonProbe(BenchRoot before,BenchRoot after)
    {
        if(before.Peaks.Count!=after.Peaks.Count)
            throw new ArgumentException("Equal lengths only in this fixture.");
        left=new(before.Peaks.Count,i=>before.Peaks[i].Area);
        right=new(after.Peaks.Count,i=>after.Peaks[i].Area);
        leftNodes=Nodes(left);
        rightNodes=Nodes(right);
        Before=Root(leftNodes);
        After=Root(rightNodes);
    }

    internal InspectionNode Before { get; }
    internal InspectionNode After { get; }

    private static DeferredInspectionList<InspectionNode> Nodes(DeferredInspectionList<double> values)
        =>new(values.Count,i=>new InspectionNode.Group(new PathSegment.Index(i),
            GroupKind.Object,[InspectionNode.Scalar.Create(Area,values[i])],declaredType:typeof(BenchPeak)));

    private static InspectionNode Root(DeferredInspectionList<InspectionNode> nodes)
        =>new InspectionNode.Group(PathSegment.Root.Instance,GroupKind.Object,
            [InspectionNode.Group.DeferredSequence(Peaks,nodes.Count,i=>nodes[i],
                typeof(IReadOnlyList<BenchPeak>))],declaredType:typeof(BenchRoot));

    private bool TryRead(int index,out Change value)
    {
        lock(gate)
        {
            if(index<changes.Count)
            {
                value=changes[index];
                return true;
            }
            while(next<left.Count)
            {
                int i=next;
                if(!EqualityComparer<double>.Default.Equals(left[i],right[i]))
                {
                    var b=(InspectionNode.Group)leftNodes[i];
                    var a=(InspectionNode.Group)rightNodes[i];
                    var path=InspectionPath.Root.Append(Peaks).Append(a.Segment).Append(Area);
                    value=new Change.Modified(path,b.Children[0],a.Children[0]);
                    changes.Add(value);
                    next++;
                    return true;
                }
                next++;
            }
            value=null!;
            return false;
        }
    }

    internal IEnumerable<Change> Changes
    {
        get
        {
            for(int i=0;TryRead(i,out var value);i++)yield return value;
        }
    }
}
