using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using StructuralInspection;
using Node = StructuralInspection.InspectionNode;

const int rounds = 5;
var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
Console.WriteLine("# v4 comparison / projection / presentation");
Console.WriteLine("| N | Change | Operation | Median µs | Allocated B |");
Console.WriteLine("|---:|---|---|---:|---:|");
foreach(int n in new[]{4096,16384})
foreach(bool all in new[]{false,true})
{
    var left=new Method(Enumerable.Range(0,n).Select(i=>new Peak(i,i)).ToArray());
    var right=new Method(Enumerable.Range(0,n).Select(i=>new Peak(i,all||i==0?-i-1:i)).ToArray());
    var before=left.Inspect();
    var after=right.Inspect();
    var comparison=before.CompareStructure(after);
    int expected=all?n:1;
    if(comparison.Changes.Count()!=expected)throw new InvalidOperationException("Unexpected change count");
    var full=comparison.Project(changesOnly:false);
    var sparse=comparison.Project();
    if(full.Changes.Count()!=expected || sparse.Changes.Count()!=expected ||
        Count(full.After!)!=after.EnumerateNodes().Count() ||
        Count(sparse.After!)!=2+2*expected)
        throw new InvalidOperationException("Unexpected projected row count");
    Report("CompareStructure",()=>before.CompareStructure(after).Changes.Count());
    Report("Project full",()=>{var x=comparison.Project(changesOnly:false);GC.KeepAlive(x);return x.Changes.Count();});
    Report("Project changes",()=>{var x=comparison.Project();GC.KeepAlive(x);return x.Changes.Count();});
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
    var comparison=b.CompareStructure(a);
    ReportRetained("Snapshot pair",()=>new[]{left.Inspect(),right.Inspect()});
    ReportRetained("CompareStructure (snapshots held)",()=>b.CompareStructure(a));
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
Console.WriteLine();
Console.WriteLine("# v3 width / depth (one last scalar change)");
Console.WriteLine("| Shape | Nodes | Path depth | Operation | Median µs | Allocated B |");
Console.WriteLine("|---|---:|---:|---|---:|---:|");
ReportShape("wide-16",new Wide16(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15),new Wide16(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, -1),static x=>x.Inspect(),static (a,b)=>a.CompareStructure(b).Changes);
ReportShape("wide-64",new Wide64(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63),new Wide64(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, -1),static x=>x.Inspect(),static (a,b)=>a.CompareStructure(b).Changes);
ReportShape("deep-4",new Deep4(new Deep3(new Deep2(new Deep1(new DeepLeaf(1))))),new Deep4(new Deep3(new Deep2(new Deep1(new DeepLeaf(2))))),static x=>x.Inspect(),static (a,b)=>a.CompareStructure(b).Changes);
ReportShape("deep-16",new Deep16(new Deep15(new Deep14(new Deep13(new Deep12(new Deep11(new Deep10(new Deep9(new Deep8(new Deep7(new Deep6(new Deep5(new Deep4(new Deep3(new Deep2(new Deep1(new DeepLeaf(1))))))))))))))))),new Deep16(new Deep15(new Deep14(new Deep13(new Deep12(new Deep11(new Deep10(new Deep9(new Deep8(new Deep7(new Deep6(new Deep5(new Deep4(new Deep3(new Deep2(new Deep1(new DeepLeaf(2))))))))))))))))),static x=>x.Inspect(),static (a,b)=>a.CompareStructure(b).Changes);
void ReportShape<T>(string shape,T left,T right,Func<T,InspectionNode> inspect,
    Func<T,T,IEnumerable<Change>> diff)
{
    var before=inspect(left);
    var after=inspect(right);
    var comparison=before.CompareStructure(after);
    var expected=diff(left,right).Single();
    if(!Equals(expected,comparison.Changes.Single()))
        throw new InvalidOperationException("Shape comparison mismatch.");
    var full=comparison.Project(changesOnly:false);
    var sparse=comparison.Project();
    int nodes=after.EnumerateNodes().Count();
    if(Count(full.After!)!=nodes || Count(sparse.After!)!=expected.Path.Count+1)
        throw new InvalidOperationException("Shape projection mismatch.");
    int depth=expected.Path.Count;
    Report("Direct Diff Any",()=>diff(left,right).Any()?1:0);
    Report("Direct Diff all",()=>diff(left,right).Count());
    Report("Inspect",()=>{var x=inspect(left);GC.KeepAlive(x);return 1;});
    Report("CompareStructure",()=>before.CompareStructure(after).Changes.Count());
    Report("Project full",()=>{var x=comparison.Project(changesOnly:false);GC.KeepAlive(x);return x.Changes.Count();});
    Report("Project changes",()=>{var x=comparison.Project();GC.KeepAlive(x);return x.Changes.Count();});
    Report("Format full",()=>FormatAll(full.After!,context));
    Report("Format changes",()=>FormatAll(sparse.After!,context));
    void Report(string op,Func<int> action)
    {
        for(int i=0;i<5;i++)_=action();
        var samples=Enumerable.Range(0,rounds).Select(_=>Measure(action)).ToArray();
        Console.WriteLine(FormattableString.Invariant($"| {shape} | {nodes} | {depth} | {op} | {samples.Select(x=>x.Us).Order().ElementAt(rounds/2):F3} | {samples.Select(x=>x.Bytes).Order().ElementAt(rounds/2):F0} |"));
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

[GenerateInspection]
public sealed record Wide16(int P00, int P01, int P02, int P03, int P04, int P05, int P06, int P07, int P08, int P09, int P10, int P11, int P12, int P13, int P14, int P15);

[GenerateInspection]
public sealed record Wide64(int P00, int P01, int P02, int P03, int P04, int P05, int P06, int P07, int P08, int P09, int P10, int P11, int P12, int P13, int P14, int P15, int P16, int P17, int P18, int P19, int P20, int P21, int P22, int P23, int P24, int P25, int P26, int P27, int P28, int P29, int P30, int P31, int P32, int P33, int P34, int P35, int P36, int P37, int P38, int P39, int P40, int P41, int P42, int P43, int P44, int P45, int P46, int P47, int P48, int P49, int P50, int P51, int P52, int P53, int P54, int P55, int P56, int P57, int P58, int P59, int P60, int P61, int P62, int P63);

public sealed record DeepLeaf(int Value);

public sealed record Deep1(DeepLeaf Child);

public sealed record Deep2(Deep1 Child);

public sealed record Deep3(Deep2 Child);

[GenerateInspection]
public sealed record Deep4(Deep3 Child);

public sealed record Deep5(Deep4 Child);

public sealed record Deep6(Deep5 Child);

public sealed record Deep7(Deep6 Child);

public sealed record Deep8(Deep7 Child);

public sealed record Deep9(Deep8 Child);

public sealed record Deep10(Deep9 Child);

public sealed record Deep11(Deep10 Child);

public sealed record Deep12(Deep11 Child);

public sealed record Deep13(Deep12 Child);

public sealed record Deep14(Deep13 Child);

public sealed record Deep15(Deep14 Child);

[GenerateInspection]
public sealed record Deep16(Deep15 Child);
