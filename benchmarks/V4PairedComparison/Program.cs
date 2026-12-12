using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using StructuralInspection;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
int n=int.Parse(args[0],CultureInfo.InvariantCulture);
Console.WriteLine($"# {typeof(InspectionNode).Assembly.GetName().Version}; {RuntimeInformation.FrameworkDescription}; {RuntimeInformation.ProcessArchitecture}; N={n}");
Console.WriteLine("| Backend | Shape | Changes | Operation | Median us | Allocated B |");
Console.WriteLine("|---|---|---|---|---:|---:|");
foreach(bool reflection in new[]{false,true})
foreach(bool keyed in new[]{false,true})
foreach(string scenario in new[]{"none","first","last","all"})
{
    int[] left=Enumerable.Range(0,n).ToArray();
    int[] right=left.Select((x,i)=>scenario=="all"||scenario=="first"&&i==0||scenario=="last"&&i==n-1?-x-1:x).ToArray();
    var before=new BenchRoot(keyed?[]:left,keyed?left.Select((v,i)=>new BenchRow(i,v)).ToArray():[]);
    var after=new BenchRoot(keyed?[]:right,keyed?right.Select((v,i)=>new BenchRow(i,v)).ToArray():[]);
    int expected=scenario=="none"?0:scenario=="all"?n:1;
    Comparison Compare()=>reflection?ReflectionInspection.CompareStructure(before,after):before.CompareStructure(after);
    InspectionNode Inspect()=>reflection?ReflectionInspection.Inspect(before):before.Inspect();
#if V4
    bool Has()=>Compare().HasChanges;
    IEnumerable<Change> Diff()=>Compare().Changes;
#else
    IEnumerable<Change> Diff()=>reflection?ReflectionInspection.Diff(before,after):before.Diff(after);
    bool Has()=>Diff().Any();
#endif
    if(Count(Diff())!=expected||Count(Compare().Changes)!=expected||Has()!=(expected>0))
        throw new InvalidOperationException("Change count mismatch.");
    var cached=Compare();
    if(Count(cached.Changes)!=expected)throw new InvalidOperationException("Cached count mismatch.");
    var projected=cached.Project(changesOnly:false);
    if(projected.Changes.Count!=expected)throw new InvalidOperationException("Projection mismatch.");
    Report("HasChanges",()=>Has()?1:0);
    Report("Diff enumerate",()=>Count(Diff()));
    Report("Compare enumerate",()=>Count(Compare().Changes));
    Report("Compare cached foreach",()=>Count(cached.Changes));
    Report("Compare and full projection",()=>Compare().Project(changesOnly:false).Changes.Count);
    Report("Inspect full traversal",()=>CountNodes(Inspect()));

    void Report(string op,Func<int> action)
    {
        for(int i=0;i<8;i++)_=action();
        var samples=Enumerable.Range(0,5).Select(_=>Measure(action)).ToArray();
        Console.WriteLine(FormattableString.Invariant($"| {(reflection?"reflection":"generated")} | {(keyed?"keyed":"scalar")} | {scenario} | {op} | {samples.Select(x=>x.Us).Order().ElementAt(2):F3} | {samples.Select(x=>x.Bytes).Order().ElementAt(2):F0} |"));
    }
}

static int Count(IEnumerable<Change> changes)
{
    int count=0;
    foreach(var change in changes){GC.KeepAlive(change);count++;}
    return count;
}
static int CountNodes(InspectionNode node)
{
    int count=1;
    if(node is InspectionNode.Group g)
        foreach(var child in g.Children)count+=CountNodes(child);
    return count;
}
static (double Us,double Bytes) Measure(Func<int> action)
{
    int count=1,checksum=0;
    while(count<1048576)
    {
        long start=Stopwatch.GetTimestamp();
        for(int i=0;i<count;i++)checksum^=action();
        if(Stopwatch.GetElapsedTime(start).TotalMilliseconds>=15)break;
        count*=2;
    }
    long before=GC.GetAllocatedBytesForCurrentThread(),ts=Stopwatch.GetTimestamp();
    for(int i=0;i<count;i++)checksum^=action();
    var us=Stopwatch.GetElapsedTime(ts).TotalMicroseconds/count;
    var bytes=(GC.GetAllocatedBytesForCurrentThread()-before)/(double)count;
    GC.KeepAlive(checksum);
    return (us,bytes);
}
[GenerateInspection] public sealed record BenchRoot(IReadOnlyList<int> Values,IReadOnlyList<BenchRow> Rows);
public sealed record BenchRow([property:InspectionKey] int Id,int Value);
