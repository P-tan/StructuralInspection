using System.Diagnostics;
using System.Globalization;
using StructuralInspection;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int n = 4096;
var before = new Run(Enumerable.Range(1, n).Select(i => new Peak(i, i)).ToArray());
var order = args.Contains("--reverse") ? new[] { true, false } : [false, true];
Console.WriteLine("| Reflection | Changes | Changes only | Rows | Median µs | Median B |");
Console.WriteLine("|---|---:|---|---:|---:|---:|");
foreach (bool reflection in order)
foreach (var count in new[] {0, 1, n})
foreach (bool only in order)
{
    var after = new Run(before.Peaks.Select((p,i) => new Peak(p.Id, i < count ? -p.Area : p.Area)).ToArray());
    int Measure()
    {
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);
        var view = comparison.Project(changesOnly: only);
        int rows = 0;
        foreach (var _ in view.EnumerateRows()) rows++;
        if (view.Changes.Count != count) throw new InvalidOperationException("Wrong event count");
        return rows;
    }
    var expected = Measure();
    for (int i = 0; i < 4; i++)
        if (Measure() != expected) throw new InvalidOperationException("Unstable rows");
    double[] times = new double[9];
    long[] bytes = new long[9];
    for (int i = 0; i < times.Length; i++)
    {
        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int j = 0; j < 5; j++)
            if (Measure() != expected) throw new InvalidOperationException("Unstable rows");
        times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / 5;
        bytes[i] = (GC.GetAllocatedBytesForCurrentThread() - startBytes) / 5;
    }
    Console.WriteLine($"| {reflection} | {count} | {only} | {expected} | {times.Order().ElementAt(4):F2} | {bytes.Order().ElementAt(4)} |");
}

[GenerateInspection]
public sealed record Run(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, int Area);
