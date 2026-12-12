using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using KellermanSoftware.CompareNetObjects;
using StructuralInspection;
using Smart = SmartObjectDiffKit.ObjectDiffer;
using ObjectDiffer = ObjectDiff.ObjectDiffer;
using Node = StructuralInspection.InspectionNode;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
Console.WriteLine($"# Competitor comparison: {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}, CPU count {Environment.ProcessorCount}");
#if V4
const string siVersion="v4";
#else
const string siVersion="v3.0.0";
#endif
Console.WriteLine($"Source build: StructuralInspection {siVersion}; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0");
Console.WriteLine("Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.");
var cno = new CompareLogic();
cno.Config.MaxDifferences = int.MaxValue;
cno.Config.IgnoreCollectionOrder = true;
cno.Config.CollectionMatchingSpec.Add(typeof(Peak), new[] { nameof(Peak.Id) });
var smart = Smart.Create().Build();
var aqua = new Aqua.GraphCompare.GraphComparer();
var options = new ObjectDiff.DiffOptions().MatchCollectionElementsByKey<Peak>(p => p.Id);
var cnoFirst = new CompareLogic();
cnoFirst.Config.MaxDifferences = 1;
cnoFirst.Config.IgnoreCollectionOrder = true;
cnoFirst.Config.CollectionMatchingSpec.Add(typeof(Peak), new[] { nameof(Peak.Id) });
var adapters = new Adapter[]
{
#if V4
    new("SI v4 generated", (b,a) => b.CompareStructure(a).Changes.ToArray(), (b,a) => b.CompareStructure(a).HasChanges,
        (b,a) => b.CompareStructure(a).Changes.Select(SiFact).ToArray()),
    new("SI v4 reflection", (b,a) => ReflectionInspection.CompareStructure(b,a).Changes.ToArray(), (b,a) => ReflectionInspection.CompareStructure(b,a).HasChanges,
        (b,a) => ReflectionInspection.CompareStructure(b,a).Changes.Select(SiFact).ToArray()),
#else
    new("SI v3 generated", (b,a) => b.Diff(a).ToArray(), (b,a) => b.Diff(a).Any(),
        (b,a) => b.Diff(a).Select(SiFact).ToArray()),
    new("SI v3 reflection", (b,a) => ReflectionInspection.Diff(b,a).ToArray(), (b,a) => ReflectionInspection.Diff(b,a).Any(),
        (b,a) => ReflectionInspection.Diff(b,a).Select(SiFact).ToArray()),
#endif
    new("CompareNETObjects", (b,a) => cno.Compare(b,a), (b,a) => !cnoFirst.Compare(b,a).AreEqual,
        (b,a) => cno.Compare(b,a).Differences.Select(d => new Fact("Modified", d.GetShortItem(), d.Object1Value, d.Object2Value)).ToArray()),
    new("SmartObjectDiffKit", (b,a) => smart.Compare(b,a), (b,a) => !smart.Compare(b,a).IsEqual,
        (b,a) => smart.Compare(b,a).Differences.Select(d => new Fact(d.DifferenceType.ToString(), d.PropertyPath, Text(d.OldValue), Text(d.NewValue))).ToArray()),
    new("aqua-graphcompare", (b,a) => aqua.Compare(b,a), (b,a) => !aqua.Compare(b,a).IsMatch,
        (b,a) => aqua.Compare(b,a).Deltas.Select(AquaFact).ToArray()),
    new("ObjectDiff.NET", (b,a) => ObjectDiffer.Compare(b,a,options), (b,a) => !ObjectDiffer.Compare(b,a,options).AreEqual,
        (b,a) => ObjectDiffer.Compare(b,a,options).Changes.Select(d => new Fact(d.Kind.ToString(), d.Path.ToString()!, Text(d.OldValue), Text(d.NewValue))).ToArray())
};
if(args.Contains("--si-only"))adapters=adapters.Where(x=>x.Name.StartsWith("SI ",StringComparison.Ordinal)).ToArray();
if(args.Contains("--reverse"))Array.Reverse(adapters);
Console.WriteLine();
Console.WriteLine("## Full result and change-existence (same-key same-order input)");
Console.WriteLine("| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |");
Console.WriteLine("|---:|---|---|---|---:|---:|---:|---:|");
// Distinguish the logical key from both the position and the measured value.
const int firstKey = 10_000;
foreach (int n in args.Contains("--features-only") ? Array.Empty<int>() : new[] { 128, 1024, 4096 })
foreach (string scenario in new[] { "none", "first", "last", "sparse", "all" })
{
    bool Changed(int i) => scenario switch { "first" => i == 0, "last" => i == n-1, "sparse" => i % 10 == 0, "all" => true, _ => false };
    var b = new Method(Enumerable.Range(0,n).Select(i => new Peak(firstKey + i, i+1, i%8)).ToArray());
    var a = new Method(Enumerable.Range(0,n).Select(i => new Peak(firstKey + i, Changed(i) ? -i-1 : i+1, i%8)).ToArray());
    var expected = Enumerable.Range(0,n).Where(Changed).Select(i => (Old: (i+1).ToString(), New: (-i-1).ToString())).ToHashSet();
    // Do not time a comparison with incompatible output. Verify each adapter's
    // exact modified leaf/value pair set, and key/field path (the path syntax differs).
    foreach (var adapter in adapters)
    {
        // Prior run measured ~3 s and 3.55 GB allocated per call at 1024
        // elements for aqua; 4096 exceeded the workflow's time budget.
        // Preserve that observation rather than silently retrying.
        if (n > 128 && adapter.Name == "aqua-graphcompare")
        {
            Console.WriteLine($"| {n} | {scenario} | {adapter.Name} | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |");
            continue;
        }
        try
        {
            var actual = adapter.Facts(b,a);
            if (actual.Length != expected.Count ||
                actual.Any(d => d.Kind != "Modified" || !d.Path.EndsWith(".Area",StringComparison.Ordinal) ||
                    !expected.Contains((d.Old,d.New)) || !ContainsKey(d.Path,firstKey + int.Parse(d.Old) - 1)) ||
                actual.Select(d => (d.Old,d.New)).Distinct().Count() != expected.Count ||
                adapter.Any(b,a) != (expected.Count != 0))
            {
                Console.WriteLine($"| {n} | {scenario} | {adapter.Name} | INVALID: {actual.Length}/{expected.Count} | - | - | - | - |");
                if (actual.Length > 0) Console.WriteLine($"<!-- sample: {actual[0]} -->");
                continue;
            }
            Report(n,scenario,adapter.Name,"Full",() => adapter.Full(b,a));
            Report(n,scenario,adapter.Name,"Any",() => adapter.Any(b,a));
        }
        catch(Exception ex)
        {
            Console.WriteLine($"| {n} | {scenario} | {adapter.Name} | ERROR {ex.GetType().Name} | - | - | - | - |");
        }
    }
}
Console.WriteLine();
Console.WriteLine("## Feature probes (observed native events; no speed ranking for different semantics)");
foreach (var (name,b,a) in new (string,Method,Method)[]
{
    ("key distinct from position",new(new Peak[] {new(73,10,1)}),new(new Peak[] {new(73,20,1)})),
    ("duplicate key",new(new Peak[] {new(73,10,1),new(73,11,2)}),new(new Peak[] {new(73,12,1)})),
    ("reorder only",new(new Peak[] {new(1,10,0),new(2,20,0),new(3,30,0)}),new(new Peak[] {new(3,30,0),new(1,10,0),new(2,20,0)})),
    ("key insert/remove/change",new(new Peak[] {new(1,10,0),new(2,20,0),new(3,30,0)}),new(new Peak[] {new(3,31,0),new(1,10,0),new(4,40,0)})),
    ("empty collection",new(Array.Empty<Peak>()),new(new Peak[] { new(1,10,0) }))
})
{
    Console.WriteLine($"### {name}");
    foreach(var adapter in adapters)
    {
        try
        {
            var facts=adapter.Facts(b,a);
            Console.WriteLine($"- {adapter.Name}: {facts.Length} native events");
            foreach(var fact in facts) Console.WriteLine($"  - {fact.Kind}: {fact.Path} ({fact.Old} -> {fact.New})");
        }
        catch(Exception ex) { Console.WriteLine($"- {adapter.Name}: threw {ex.GetType().Name}"); }
    }
}

#if V4
if (!args.Contains("--si-only"))
{
    // These probes compare native outputs only. A count alone cannot prove equivalent semantics.
    foreach (var (name, before, after) in new (string, Sample, Sample)[]
    {
        ("nested value", new(new(1),new()), new(new(2),new())),
        ("null parent", new(null,new()), new(new(2),new())),
        ("missing map key to null", new(null,new()), new(null,new() { ["a"] = null })),
        ("null map value to zero", new(null,new() { ["a"] = null }), new(null,new() { ["a"] = 0 }))
    })
    {
        Console.WriteLine($"### {name}");
        Probe("SI v4 generated", () => before.CompareStructure(after).Changes.Count());
        Probe("SI v4 reflection", () => ReflectionInspection.CompareStructure(before,after).Changes.Count());
        Probe("CompareNETObjects", () => cno.Compare(before,after).Differences.Count());
        Probe("SmartObjectDiffKit", () => smart.Compare(before,after).Differences.Count());
        Probe("ObjectDiff.NET", () => ObjectDiffer.Compare(before,after,options).Changes.Count());
        Probe("aqua-graphcompare", () => aqua.Compare(before,after).Deltas.Count());
    }
    var matrix = new int[,] { { 1, 2 } };
    foreach (var (name, other) in new (string, int[,])[]
    {
        ("matrix element", new int[,] { { 1, 3 } }),
        ("matrix shape only", new int[,] { { 1 }, { 2 } })
    })
    {
        Console.WriteLine($"### {name}");
        Probe("SI v4 reflection", () => ReflectionInspection.CompareStructure(matrix,other).Changes.Count());
        Probe("CompareNETObjects", () => cno.Compare(matrix,other).Differences.Count());
        Probe("SmartObjectDiffKit", () => smart.Compare(matrix,other).Differences.Count());
        Probe("ObjectDiff.NET", () => ObjectDiffer.Compare(matrix,other,options).Changes.Count());
        Probe("aqua-graphcompare", () => aqua.Compare(matrix,other).Deltas.Count());
    }
}

static void Probe(string library, Func<int> count)
{
    try { Console.WriteLine($"- {library}: {count()} native events"); }
    catch (Exception ex) { Console.WriteLine($"- {library}: threw {ex.GetType().Name}"); }
}
#endif

static Fact AquaFact(Aqua.GraphCompare.Delta delta)
{
    // Recover actual identity from breadcrumb objects, not display text or values.
    Peak? peak = null;
    for (Aqua.GraphCompare.Breadcrumb? crumb = delta.Breadcrumb; crumb is not null; crumb = crumb.Parent)
    {
        peak = crumb.ItemFrom?.Instance as Peak ?? crumb.ItemTo?.Instance as Peak;
        if (peak is not null) break;
    }
    var member = delta.PropertyFrom?.Name ?? delta.PropertyTo?.Name;
    string path = peak is null ? delta.Breadcrumb.ToString() ?? "" :
        "Peaks[" + peak.Id + "]" + (member is null ? "" : "." + member);
    string kind = delta.ChangeType switch
    {
        Aqua.GraphCompare.ChangeType.Update => "Modified",
        Aqua.GraphCompare.ChangeType.Insert => "Added",
        Aqua.GraphCompare.ChangeType.Delete => "Removed",
        _ => delta.ChangeType.ToString()
    };
    return new Fact(kind,path,Text(delta.Old.Value),Text(delta.New.Value));
}
static bool ContainsKey(string path,int key)
{
    // Accept differing native path syntax but require an exact numeric token,
    // not a substring of another numeric key. Model has no other numeric path component.
    var tokens=System.Text.RegularExpressions.Regex.Matches(path,@"\d+");
    return tokens.Count==1 && tokens[0].Value==key.ToString(CultureInfo.InvariantCulture);
}
static string Text(object? value) => Convert.ToString(value,CultureInfo.InvariantCulture) ?? "<null>";
static Fact SiFact(Change change)
{
    string path=string.Concat(change.Path.Select(s => s switch
    {
        PathSegment.Member m => "."+m.Id,
        PathSegment.Key k => "["+Text(k.Value)+"]",
        PathSegment.Index i => "["+i.Position+"]",
        _ => ""
    }));
    return change switch
    {
        Change.Modified { Before:Node.Scalar b,After:Node.Scalar a } => new("Modified",path,Text(b.Value),Text(a.Value)),
        _ => new(change.GetType().Name,path,"<structural>","<structural>")
    };
}
static void Report(int n,string scenario,string library,string operation,Func<object> action)
{
    // Batch calibration and warmup excluded. All operations retain their native
    // result until after the call, without converting it to a common DTO in timing.
    for(int i=0;i<12;i++) GC.KeepAlive(action());
    int batch=1;
    while(batch<65536)
    {
        var start=Stopwatch.GetTimestamp();
        for(int i=0;i<batch;i++) GC.KeepAlive(action());
        if(Stopwatch.GetElapsedTime(start).TotalMilliseconds>=25) break;
        batch*=2;
    }
    var time=new double[5]; var alloc=new double[5];
    for(int sample=0;sample<5;sample++)
    {
        var bytes=GC.GetAllocatedBytesForCurrentThread();
        var start=Stopwatch.GetTimestamp();
        for(int i=0;i<batch;i++) GC.KeepAlive(action());
        time[sample]=Stopwatch.GetElapsedTime(start).TotalMicroseconds/batch;
        alloc[sample]=(GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)batch;
    }
    Array.Sort(time);Array.Sort(alloc);
    Console.WriteLine(FormattableString.Invariant($"| {n} | {scenario} | {library} | {operation} | {time[2]:F3} | {time[0]:F3} | {time[4]:F3} | {alloc[2]:F0} |"));
}
internal sealed record Fact(string Kind,string Path,string Old,string New);
internal sealed record Adapter(string Name,Func<Method,Method,object> Full,Func<Method,Method,bool> Any,Func<Method,Method,Fact[]> Facts);
[GenerateInspection]
public sealed record Method(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property:InspectionKey,SmartObjectDiffKit.DiffKey,Aqua.GraphCompare.ObjectKey] int Id,int Area,int Channel);

#if V4
[GenerateInspection]
public sealed record Sample(Parent? Parent, Dictionary<string, int?> Values);
public sealed record Parent(int Reading);
#endif
