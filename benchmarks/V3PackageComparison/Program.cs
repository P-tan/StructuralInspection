using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using StructuralInspection;
#if V3
using Snapshot = StructuralInspection.InspectionNode;
using Group = StructuralInspection.InspectionNode.Group;
#else
using Snapshot = StructuralInspection.ValueTree;
#endif

int N=args.Length>0 && int.TryParse(args[0],out var size)?size:4096;
const int rounds=5;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
Console.WriteLine($"# パッケージ性能測定: {typeof(Snapshot).Assembly.GetName().Version}");
Console.WriteLine($"{RuntimeInformation.FrameworkDescription}; {RuntimeInformation.OSDescription}; {RuntimeInformation.ProcessArchitecture}; N={N}; {rounds}回の中央値");
Console.WriteLine("| 経路 | 形状 | 変更 | 操作 | µs | B |");
Console.WriteLine("|---|---|---|---|---:|---:|");
if(args.Contains("--inspect-only"))
{
    // Isolate the default positional Inspect from the preceding Diff workload.
    var root=new BenchRoot(Enumerable.Range(0,N).ToArray(),[]);
    var result=root.Inspect();
    if(result is not Group)throw new InvalidOperationException("Unexpected root shape");
    Report("generated","sequence","none","IsolatedInspect",()=>{GC.KeepAlive(root.Inspect());return 1;});
    return;
}
var labelBuilder= 
#if V2
    InspectionOptions.CreateBuilder();
labelBuilder.For<int>().Equality(EqualityComparer<int>.Default);
var options=labelBuilder.Build();
var compositeBuilder=InspectionOptions.CreateBuilder();
#if V3
compositeBuilder.For<BenchItem>().KeyBy(x=>(x.Channel,x.Id));
#else
compositeBuilder.For<BenchItem>().Key(x=>x.Channel,x=>x.Id);
#endif
var composite=compositeBuilder.Build();
#else
    0;
GC.KeepAlive(labelBuilder);
#endif

foreach(var keyed in new[]{false,true})
foreach(var scenario in new[]{"none","first","last","all"})
{
    var a=Enumerable.Range(0,N).ToArray();
    var b=a.Select((v,i)=>scenario=="all"||scenario=="first"&&i==0||scenario=="last"&&i==N-1?-v-1:v).ToArray();
    var left=new BenchRoot(keyed?[]:a,keyed?a.Select((v,i)=>new BenchItem(i,i%8,v)).ToArray():[]);
    var right=new BenchRoot(keyed?[]:b,keyed?b.Select((v,i)=>new BenchItem(i,i%8,v)).ToArray():[]);
    var expected=scenario=="none"?0:scenario=="all"?N:1;
    string shape=keyed?"keyed":"sequence";
    Run("generated",shape,scenario,()=>left.Inspect(),()=>left.Diff(right),expected);
#if V2
    Run("configured",shape,scenario,()=>left.Inspect(options),()=>left.Diff(right,options),expected);
    Run("reflection",shape,scenario,()=>ReflectionInspection.Inspect(left,options),()=>ReflectionInspection.Diff(left,right,options),expected);
    if(keyed)Run("composite",shape,scenario,()=>left.Inspect(composite),()=>left.Diff(right,composite),expected);
#endif
}
var deepA=MakeDeep(64,1);
var deepB=MakeDeep(64,2);
Run("generated","depth64","leaf",()=>deepA.Inspect(),()=>deepA.Diff(deepB),1);
#if V2
Run("reflection","depth64","leaf",()=>ReflectionInspection.Inspect(deepA),()=>ReflectionInspection.Diff(deepA,deepB),1);
var coldLeft=new BenchRoot([1,2,3],[]);
var coldRight=new BenchRoot([4,2,3],[]);
Report("configured","small","first","new-options+bind+Any",()=>
{
    var builder=InspectionOptions.CreateBuilder();
    builder.For<int>().Equality(EqualityComparer<int>.Default);
    return coldLeft.Diff(coldRight,builder.Build()).Any()?1:0;
});
Report("reflection","small","first","new-options+bind+Any",()=>
{
    var builder=InspectionOptions.CreateBuilder();
    builder.For<int>().Equality(EqualityComparer<int>.Default);
    return ReflectionInspection.Diff(coldLeft,coldRight,builder.Build()).Any()?1:0;
});
#endif

static DeepNode MakeDeep(int depth,int value)
{
    var node=new DeepNode(value,[]);
    for(int i=0;i<depth;i++)node=new DeepNode(0,[node]);
    return node;
}
void Run(string backend,string shape,string scenario,Func<Snapshot> inspect,Func<IEnumerable<Change>> diff,int expected)
{
    if(diff().Count()!=expected)throw new InvalidOperationException("Unexpected diff count");
    Report(backend,shape,scenario,"Any",()=>diff().Any()?1:0);
    Report(backend,shape,scenario,"Enumerate",()=>{int count=0;foreach(var change in diff()){GC.KeepAlive(change);count++;}return count;});
    Report(backend,shape,scenario,"Full",()=>diff().ToImmutableArray().Length);
    // Inspect is independent of the after snapshot; only one scenario needed.
    if(scenario=="none"||shape=="depth64")
        Report(backend,shape,scenario,"Inspect",()=>{GC.KeepAlive(inspect());return 1;});
}
void Report(string backend,string shape,string scenario,string op,Func<int> action)
{
    for(int i=0;i<30;i++)_=action();
    var samples=Enumerable.Range(0,rounds).Select(_=>Measure(action)).ToArray();
    Console.WriteLine(FormattableString.Invariant($"| {backend} | {shape} | {scenario} | {op} | {samples.Select(x=>x.Us).Order().ElementAt(rounds/2):F3} | {samples.Select(x=>x.Bytes).Order().ElementAt(rounds/2):F0} |"));
}
static (double Us,double Bytes) Measure(Func<int> action)
{
    int count=1,checksum=0;
    while(count<1048576)
    {
        var start=Stopwatch.GetTimestamp();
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

[GenerateInspection] public sealed record BenchRoot(IReadOnlyList<int> Values,IReadOnlyList<BenchItem> Items);
public sealed record BenchItem([property:InspectionKey] int Id,int Channel,int Value);
[GenerateInspection] public sealed record DeepNode(int Value,IReadOnlyList<DeepNode> Children);
