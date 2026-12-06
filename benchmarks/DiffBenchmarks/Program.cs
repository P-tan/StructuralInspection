using System.Collections.Immutable;
using System.Diagnostics;
using StructuralInspection;
using StructuralInspectionBaseline;
using New = StructuralInspection;
using Old = StructuralInspectionBaseline;

const int size = 4096;
const int rounds = 7;
Console.WriteLine("# Diff benchmark");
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
    var newCount = newA.Diff(newB).Count();
    if (oldCount != newCount) throw new Exception("Mismatched baseline");
    var expected = scenario == "all" ? size : scenario == "none" ? 0 : 1;
    if (newCount != expected) throw new Exception("Unexpected difference count");
    Compare(keyed, scenario, "Any", () => oldA.Diff(oldB).Any() ? 1 : 0, () => newA.Diff(newB).Any() ? 1 : 0);
    Compare(keyed, scenario, "Enumerate", () => CountEager(oldA.Diff(oldB)), () => CountLazy(newA.Diff(newB)));
    Compare(keyed, scenario, "Full", () => oldA.Diff(oldB).Length, () => newA.Diff(newB).ToImmutableArray().Length);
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
[New.GenerateInspection] public sealed record NewRoot(IReadOnlyList<int> Values, IReadOnlyList<NewItem> Items);
public sealed record NewItem([property: New.InspectionKey] int Id, int Value);
