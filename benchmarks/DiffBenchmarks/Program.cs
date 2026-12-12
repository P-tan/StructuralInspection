using System.Collections.Immutable;
using System.Diagnostics;
using StructuralInspection;
using StructuralInspectionBaseline;
using New = StructuralInspection;
using Old = StructuralInspectionBaseline;

const int size = 4096;
const int rounds = 7;
Console.WriteLine("# v4 CompareStructure / legacy eager Diff benchmark");
Console.WriteLine();
Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}; {System.Runtime.InteropServices.RuntimeInformation.OSDescription}; {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}; N={size}; median of {rounds} rounds.");
Console.WriteLine();
Console.WriteLine("| Shape | Changes | Operation | Eager µs | Lazy µs | Eager B | Lazy B | Speedup |");
Console.WriteLine("|---|---|---|---:|---:|---:|---:|---:|");
foreach (var keyed in new[] { false, true })
foreach (var scenario in new[] { "none", "first", "last", "all" })
{
    var a = Enumerable.Range(0, size).ToArray();
    var b = a.Select((v, i) => scenario == "all" || scenario == "first" && i == 0 || scenario == "last" && i == size - 1 ? -v - 1 : v).ToArray();
    var oldA = new OldRoot(keyed ? Array.Empty<int>() : a, keyed ? a.Select((v,i) => new OldItem(i,v)).ToArray() : Array.Empty<OldItem>());
    var oldB = new OldRoot(keyed ? Array.Empty<int>() : b, keyed ? b.Select((v,i) => new OldItem(i,v)).ToArray() : Array.Empty<OldItem>());
    var newA = new NewRoot(keyed ? Array.Empty<int>() : a, keyed ? a.Select((v,i) => new NewItem(i,v)).ToArray() : Array.Empty<NewItem>());
    var newB = new NewRoot(keyed ? Array.Empty<int>() : b, keyed ? b.Select((v,i) => new NewItem(i,v)).ToArray() : Array.Empty<NewItem>());
    var oldCount = oldA.Diff(oldB).Length;
    var newCount = newA.CompareStructure(newB).Changes.Count();
    if (oldCount != newCount) throw new Exception("Mismatched baseline");
    var expected = scenario == "all" ? size : scenario == "none" ? 0 : 1;
    if (newCount != expected) throw new Exception("Unexpected difference count");
    Compare(keyed, scenario, "Any", () => oldA.Diff(oldB).Any() ? 1 : 0, () => newA.CompareStructure(newB).HasChanges ? 1 : 0);
    Compare(keyed, scenario, "Enumerate", () => CountEager(oldA.Diff(oldB)), () => CountLazy(newA.CompareStructure(newB).Changes));
    Compare(keyed, scenario, "Full", () => oldA.Diff(oldB).Length, () => newA.CompareStructure(newB).Changes.ToImmutableArray().Length);
}

Console.WriteLine();
Console.WriteLine("## Policy/format metadata (all changed)");
Console.WriteLine("| Metadata | Operation | µs | Allocated B |");
Console.WriteLine("|---|---|---:|---:|");
var values=Enumerable.Range(0,size).ToArray();
var changed=values.Select(x=>-x-1).ToArray();
var policy=new IntPolicy();
var plainA=new MetadataRoot(values);
var plainB=new MetadataRoot(changed);
var formattedA=new FormattedMetadataRoot(values);
var formattedB=new FormattedMetadataRoot(changed);
var builder=InspectionConfiguration.CreateBuilder();
builder.For<int>().Equality(policy);
var options=builder.Build();
MeasureMetadata("default",()=>plainA.Inspect(),()=>plainA.CompareStructure(plainB).Changes);
MeasureMetadata("format",()=>formattedA.Inspect(),()=>formattedA.CompareStructure(formattedB).Changes);
MeasureMetadata("comparer",()=>plainA.Inspect(options),()=>plainA.CompareStructure(plainB,options).Changes);
MeasureMetadata("both",()=>formattedA.Inspect(options),()=>formattedA.CompareStructure(formattedB,options).Changes);

// Actual public v4 comparison on flat positional rows. The wrapped
// collection incurs one-time capture before using the same typed value plane.
Console.WriteLine();
Console.WriteLine("## v4 positional row comparison (N=8192)");
Console.WriteLine("| Backend | Input | Changes | Operation | Median µs | Allocated B |");
Console.WriteLine("|---|---|---|---|---:|---:|");
const int rowCount=8192;
foreach(var scenario in new[]{"none","first","last","all"})
{
    var left=Enumerable.Range(0,rowCount).Select(i=>new RowValue(i,i*0.5)).ToArray();
    var right=left.Select((v,i)=>scenario=="all" || scenario=="first"&&i==0 || scenario=="last"&&i==rowCount-1
        ? new RowValue(-v.A-1,v.B) : new RowValue(v.A,v.B)).ToArray();
    int expected=scenario=="all"?rowCount:scenario=="none"?0:1;
    foreach(bool reflection in new[]{false,true})
    foreach(bool indexable in new[]{true,false})
    {
        var before=new RowRoot(indexable?left:new RowCollection<RowValue>(left));
        var after=new RowRoot(indexable?right:new RowCollection<RowValue>(right));
        New.Comparison Create()=>reflection?New.ReflectionInspection.CompareStructure(before,after):before.CompareStructure(after);
        var cached=Create();
        if(CountLazy(cached.Changes)!=expected || cached.HasChanges!=(expected!=0))
            throw new InvalidOperationException("Positional row comparison mismatch.");
        foreach(var (op,action) in new (string,Func<int>)[]{
            ("HasChanges",()=>Create().HasChanges?1:0),
            ("all changes",()=>CountLazy(Create().Changes)),
            ("cached foreach",()=>CountLazy(cached.Changes))})
        {
            for(int i=0;i<10;i++)_=action();
            var samples=Enumerable.Range(0,rounds).Select(_=>Measure(action)).ToArray();
            Console.WriteLine(FormattableString.Invariant($"| {(reflection?"reflection":"generated")} | {(indexable?"array":"non-indexable")} | {scenario} | {op} | {samples.Select(x=>x.Us).Order().ElementAt(rounds/2):F2} | {samples.Select(x=>x.Bytes).Order().ElementAt(rounds/2):F0} |"));
        }
    }
}

// Incremental retained heap, not allocation traffic. Keep the same inputs
// alive and average eight independently created comparison results.
Console.WriteLine();
Console.WriteLine("## v4 retained comparison heap (N=8192, approximate bytes/result)");
Console.WriteLine("| Backend | Shape | Changes | Retained B |");
Console.WriteLine("|---|---|---|---:|");
foreach(bool reflection in new[]{false,true})
foreach(bool keyed in new[]{false,true})
foreach(bool all in new[]{false,true})
{
    var left=Enumerable.Range(0,rowCount).Select(i=>new NewItem(i,i)).ToArray();
    var right=Enumerable.Range(0,rowCount).Select(i=>new NewItem(i,all?-i-1:i)).ToArray();
    var b=new NewRoot(keyed?[]:left.Select(x=>x.Value).ToArray(),keyed?left:[]);
    var a=new NewRoot(keyed?[]:right.Select(x=>x.Value).ToArray(),keyed?right:[]);
    New.Comparison Create()=>reflection?New.ReflectionInspection.CompareStructure(b,a):b.CompareStructure(a);
    for(int i=0;i<3;i++)_=CountLazy(Create().Changes);
    long retained=Enumerable.Range(0,3).Select(_=>RetainedComparison(Create,all?rowCount:0)).Order().ElementAt(1);
    Console.WriteLine(FormattableString.Invariant($"| {(reflection?"reflection":"generated")} | {(keyed?"keyed row":"scalar sequence")} | {(all?"all":"none")} | {retained} |"));
}

static long RetainedComparison(Func<New.Comparison> create,int expected)
{
    const int copies=8;
    var held=new New.Comparison[copies];
    long baseline=GC.GetTotalMemory(true);
    for(int i=0;i<copies;i++)
    {
        held[i]=create();
        if(CountLazy(held[i].Changes)!=expected)throw new InvalidOperationException("Retained count mismatch.");
    }
    long retained=GC.GetTotalMemory(true)-baseline;
    GC.KeepAlive(held);GC.KeepAlive(create);
    return retained/copies;
}

Console.WriteLine();
Console.WriteLine("## Prepared field selection (keyed rows, all values changed)");
Console.WriteLine("| Source | Binding | Operation | Results | µs | Allocated B |");
Console.WriteLine("|---|---|---|---:|---:|---:|");
var source = new NewRoot([], Enumerable.Range(0, size).Select(i => new NewItem(i, i)).ToArray());
var target = new NewRoot([], source.Items.Select(row => row with { Value = -row.Value - 1 }).ToArray());
MeasureFields("generated", NewRoot.CreateFieldCatalog());
MeasureFields("reflection", New.ReflectionInspection.CreateFieldCatalog<NewRoot>(new("rows")));

void MeasureFields(string engine, New.FieldCatalog<NewRoot> catalog)
{
    var scope = new New.FieldReference(catalog.Id, new("auto:m:Items"));
    var id = new New.FieldReference(catalog.Id, new("auto:m:Items/e/m:Id"));
    var field = new New.FieldReference(catalog.Id, new("auto:m:Items/e/m:Value"));
    Run("ByKey", New.ElementSelector.ByKey(scope, size - 1), 1);
    Run("Where", New.ElementSelector.Where<int>(scope, id, key => key == size - 1), 1);
    Run("All", New.ElementSelector.All(scope), size);

    void Run(string name, New.ElementSelector selector, int expected)
    {
        var selected = catalog.Prepare(new New.FieldSelection(field, selector));
        Sample("Read", () =>
        {
            int count = 0;
            foreach (var result in selected.Read(source))
            {
                if (result is not New.FieldValue.Present) throw new InvalidOperationException("Missing field.");
                count++;
            }
            return count;
        });
        Sample("CompareStructure", () => CountLazy(selected.CompareStructure(source, target).Changes));
        var changes = selected.CompareStructure(source, target).Changes.ToArray();
        Sample("TryGetField (cached changes, warm index)", () =>
        {
            int resolved = 0;
            foreach (var change in changes)
            {
                if (!catalog.TryGetField(change, out var definition) || definition.Reference != field)
                    throw new InvalidOperationException("Unexpected field origin.");
                resolved++;
            }
            return resolved;
        });

        void Sample(string operation, Func<int> execute)
        {
            for (int i = 0; i < 3; i++)
                if (execute() != expected) throw new InvalidOperationException("Unexpected selection count.");
            var samples = Enumerable.Range(0, rounds).Select(_ => Measure(execute)).ToArray();
            var us = samples.Select(x => x.Us).Order().ElementAt(rounds / 2);
            var bytes = samples.Select(x => x.Bytes).Order().ElementAt(rounds / 2);
            Console.WriteLine(FormattableString.Invariant($"| {engine} | {name} | {operation} | {expected} | {us:F2} | {bytes:F0} |"));
        }
    }
}

// Preliminary typed-index feasibility measurement (not a full v2 Diff benchmark).
Console.WriteLine();
Console.WriteLine("## Typed key index spike");
Console.WriteLine("| Key | µs | Allocated B |");
Console.WriteLine("|---|---:|---:|");
var keyInputs = Enumerable.Range(0, size).Select(i => new KeyProbe(i % 8, i)).ToArray();
Func<KeyProbe, int> singleKey = static x => x.Id;
Func<KeyProbe, (int, int)> compositeKey = static x => (x.Channel, x.Id);
Func<int> singleIndex = () => ProbeIndex(keyInputs, singleKey);
Func<int> compositeIndex = () => ProbeIndex(keyInputs, compositeKey);
var expectedSum = size * (size - 1) / 2;
if (singleIndex() != expectedSum || compositeIndex() != expectedSum)
    throw new InvalidOperationException("Typed key probe checksum mismatch.");
for (int i = 0; i < 20; i++) { _ = singleIndex(); _ = compositeIndex(); }
var singleResults = new (double Us, double Bytes)[rounds];
var compositeResults = new (double Us, double Bytes)[rounds];
for (int i = 0; i < rounds; i++)
{
    if ((i & 1) == 0) { singleResults[i] = Measure(singleIndex); compositeResults[i] = Measure(compositeIndex); }
    else { compositeResults[i] = Measure(compositeIndex); singleResults[i] = Measure(singleIndex); }
}
foreach (var (name, results) in new[] { ("int", singleResults), ("(int, int)", compositeResults) })
    Console.WriteLine(FormattableString.Invariant($"| {name} | {results.Select(x => x.Us).Order().ElementAt(rounds / 2):F2} | {results.Select(x => x.Bytes).Order().ElementAt(rounds / 2):F0} |"));

static int ProbeIndex<TKey>(KeyProbe[] values, Func<KeyProbe, TKey> selector) where TKey : notnull
{
    var index = new Dictionary<TKey, int>(values.Length);
    foreach (var item in values) index.Add(selector(item), item.Id);
    int sum = 0;
    foreach (var item in values) sum += index[selector(item)];
    return sum;
}

void MeasureMetadata(string name,Func<New.InspectionNode> inspect,Func<IEnumerable<New.Change>> diff)
{
    if(CountLazy(diff())!=size)throw new Exception("Metadata diff count mismatch");
    foreach(var (op,action) in new (string,Func<int>)[]{
        ("Inspect",()=>{var tree=inspect();GC.KeepAlive(tree);return 1;}),
        ("Enumerate",()=>CountLazy(diff()))})
    {
        for(int i=0;i<20;i++)_=action();
        var results=Enumerable.Range(0,rounds).Select(_=>Measure(action)).ToArray();
        Console.WriteLine(FormattableString.Invariant($"| {name} | {op} | {results.Select(x=>x.Us).Order().ElementAt(rounds/2):F2} | {results.Select(x=>x.Bytes).Order().ElementAt(rounds/2):F0} |"));
    }
}

static int CountEager(IEnumerable<Old.Change> changes)
{ int count=0;foreach(var change in changes){GC.KeepAlive(change);count++;}return count; }
static int CountLazy(IEnumerable<New.Change> changes)
{ int count=0;foreach(var change in changes){GC.KeepAlive(change);count++;}return count; }

void Compare(bool keyed, string scenario, string op, Func<int> eager, Func<int> lazy)
{
    for (int i = 0; i < 20; i++) { _ = eager(); _ = lazy(); }
    var e = new (double Us, double Bytes)[rounds];
    var l = new (double Us, double Bytes)[rounds];
    for (int i = 0; i < rounds; i++)
    {
        if ((i & 1) == 0) { e[i] = Measure(eager); l[i] = Measure(lazy); }
        else { l[i] = Measure(lazy); e[i] = Measure(eager); }
    }
    double eu = e.Select(x => x.Us).Order().ElementAt(rounds / 2), lu = l.Select(x => x.Us).Order().ElementAt(rounds / 2);
    double eb = e.Select(x => x.Bytes).Order().ElementAt(rounds / 2), lb = l.Select(x => x.Bytes).Order().ElementAt(rounds / 2);
    Console.WriteLine(FormattableString.Invariant($"| {(keyed ? "keyed" : "sequence")} | {scenario} | {op} | {eu:F2} | {lu:F2} | {eb:F0} | {lb:F0} | {eu / lu:F2}x |"));
}

static (double Us, double Bytes) Measure(Func<int> action)
{
    const double targetMs = 60;
    int count = 1, checksum = 0;
    // Calibrate outside the measured interval.
    while (count < 1048576)
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < count; i++) checksum ^= action();
        if (sw.Elapsed.TotalMilliseconds >= targetMs / 2) break;
        count *= 2;
    }
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    for (int i = 0; i < count; i++) checksum ^= action();
    double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds / count;
    double bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)count;
    GC.KeepAlive(checksum);
    return (us, bytes);
}

[Old.GenerateInspection] public sealed record OldRoot(IReadOnlyList<int> Values, IReadOnlyList<OldItem> Items);
public sealed record OldItem([property: Old.InspectionKey] int Id, int Value);
[New.GenerateInspection, New.GenerateFieldCatalog("rows")] public sealed partial record NewRoot(IReadOnlyList<int> Values, IReadOnlyList<NewItem> Items);
public sealed record NewItem([property: New.InspectionKey] int Id, int Value);

[New.GenerateInspection] public sealed record MetadataRoot(IReadOnlyList<int> Values);
[New.GenerateInspection] public sealed record FormattedMetadataRoot(
    [property: New.PresentationFormatter(typeof(IntFormat),Target=New.PresentationFormatTarget.Element)] IReadOnlyList<int> Values);
public sealed class IntFormat : New.IPresentationFormatter<int>
{public static string Format(int x,System.Globalization.CultureInfo c)=>x.ToString("D6",c);}
public sealed class IntPolicy : IEqualityComparer<int>
{public bool Equals(int a,int b)=>a==b;public int GetHashCode(int x)=>x.GetHashCode();}

internal readonly record struct KeyProbe(int Channel, int Id);

[New.GenerateInspection] public sealed record RowRoot(IReadOnlyCollection<RowValue> Rows);
public sealed record RowValue(int A,double B);
public sealed class RowCollection<T>(T[] items):IReadOnlyCollection<T>
{
    public int Count=>items.Length;
    public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
}
