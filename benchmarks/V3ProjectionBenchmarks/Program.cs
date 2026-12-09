using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using StructuralInspection;
using Node = StructuralInspection.InspectionNode;

const int rounds = 5;
var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
Console.WriteLine("# v3 comparison / projection / presentation");
Console.WriteLine("| N | Change | Operation | Median µs | Allocated B |");
Console.WriteLine("|---:|---|---|---:|---:|");
foreach(int n in new[]{4096,16384})
foreach(bool all in new[]{false,true})
{
    var left=new Method(Enumerable.Range(0,n).Select(i=>new Peak(i,i)).ToArray());
    var right=new Method(Enumerable.Range(0,n).Select(i=>new Peak(i,all||i==0?-i-1:i)).ToArray());
    var before=left.Inspect();
    var after=right.Inspect();
    var comparison=before.Compare(after);
    int expected=all?n:1;
    if(comparison.Changes.Count!=expected)throw new InvalidOperationException("Unexpected change count");
    var full=comparison.Project(changesOnly:false);
    var sparse=comparison.Project();
    if(full.Changes.Count!=expected || sparse.Changes.Count!=expected ||
        Count(full.After!)!=after.EnumerateNodes().Count() ||
        Count(sparse.After!)!=2+2*expected)
        throw new InvalidOperationException("Unexpected projected row count");
    Report("Compare",()=>before.Compare(after).Changes.Count);
    Report("Project full",()=>{var x=comparison.Project(changesOnly:false);GC.KeepAlive(x);return x.Changes.Count;});
    Report("Project changes",()=>{var x=comparison.Project();GC.KeepAlive(x);return x.Changes.Count;});
    Report("Project + first scalar",()=>First(comparison.Project(changesOnly:false).After!));
    Report("Traverse full",()=>Count(full.After!));
    Report("Format full",()=>FormatAll(full.After!,context));
    Report("Format changes",()=>FormatAll(sparse.After!,context));

    void Report(string op,Func<int> action)
    {
        for(int i=0;i<5;i++)_=action();
        var samples=Enumerable.Range(0,rounds).Select(_=>Measure(action)).ToArray();
        Console.WriteLine(FormattableString.Invariant($"| {n} | {(all?"all":"first")} | {op} | {samples.Select(x=>x.Us).Order().ElementAt(rounds/2):F3} | {samples.Select(x=>x.Bytes).Order().ElementAt(rounds/2):F0} |"));
    }
}
// Retained heap estimates, separately from per-operation allocation traffic.
// For each independent sample, keep inputs alive across both GCs; create
// only the requested result after the baseline measurement.
Console.WriteLine();
Console.WriteLine("# v3 retained managed heap (incremental median bytes)");
Console.WriteLine("| N | Change | Stage | Retained B |");
Console.WriteLine("|---:|---|---|---:|");
foreach(int n in new[]{4096,16384})
foreach(bool all in new[]{false,true})
{
    var left=new Method(Enumerable.Range(0,n).Select(i=>new Peak(i,i)).ToArray());
    var right=new Method(Enumerable.Range(0,n).Select(i=>new Peak(i,all||i==0?-i-1:i)).ToArray());
    var b=left.Inspect();
    var a=right.Inspect();
    var comparison=b.Compare(a);
    ReportRetained("Snapshot pair",()=>new[]{left.Inspect(),right.Inspect()});
    ReportRetained("Compare (snapshots held)",()=>b.Compare(a));
    ReportRetained("Project full (comparison held)",()=>comparison.Project(changesOnly:false));
    ReportRetained("Project changes (comparison held)",()=>comparison.Project());
    GC.KeepAlive(left);GC.KeepAlive(right);GC.KeepAlive(b);GC.KeepAlive(a);GC.KeepAlive(comparison);

    void ReportRetained(string stage,Func<object> create)
    {
        Warm(create);
        long bytes=Enumerable.Range(0,3).Select(_=>Retained(create)).Order().ElementAt(1);
        Console.WriteLine(FormattableString.Invariant($"| {n} | {(all?"all":"first")} | {stage} | {bytes} |"));
    }
}
[MethodImpl(MethodImplOptions.NoInlining)]
static void Warm(Func<object> create)=>GC.KeepAlive(create());
[MethodImpl(MethodImplOptions.NoInlining)]
static long Retained(Func<object> create)
{
    long baseline=GC.GetTotalMemory(forceFullCollection:true);
    object result=create();
    long retained=GC.GetTotalMemory(forceFullCollection:true)-baseline;
    GC.KeepAlive(result);
    GC.KeepAlive(create);
    return retained;
}

static int Count(ProjectedNode node)
{
    int count=1;
    foreach(var child in node.Children)count+=Count(child);
    return count;
}
static int First(ProjectedNode node)
{
    if(node.Origin.Node is Node.Scalar)return 1;
    foreach(var child in node.Children)
        if(First(child)!=0)return 1;
    return 0;
}
static int FormatAll(ProjectedNode node,PresentationContext context)
{
    int sum=node.GetDisplayName(context).Length+(node.GetDisplayValue(context)?.Length??0);
    foreach(var child in node.Children)sum+=FormatAll(child,context);
    return sum;
}
static (double Us,double Bytes) Measure(Func<int> action)
{
    int count=1,checksum=0;
    while(count<65536)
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

[GenerateInspection] public sealed record Method(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property:InspectionKey] int Id,int Area);
