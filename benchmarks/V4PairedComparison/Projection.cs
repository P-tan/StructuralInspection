using System.Diagnostics;
using System.Globalization;
using StructuralInspection;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int n = 4096, batches = 9, iterations = 5;
var before = new Run(Enumerable.Range(1, n).Select(i => new Peak(i, i)).ToArray());
var order = args.Contains("--reverse") ? new[] { true, false } : [false, true];
Console.WriteLine("| Reflection | Changes | Changes only | Rows | Median µs | Median B |");
Console.WriteLine("|---|---:|---|---:|---:|---:|");
foreach (bool reflection in order)
foreach (int count in new[] { 0, 1, n })
foreach (bool only in order)
{
    var after = new Run(before.Peaks.Select((p, i) => new Peak(p.Id, i < count ? -p.Area : p.Area)).ToArray());
    // Full: root, collection, and each peak with Id and Area.
    // Filtered: root, then the collection and only each changed peak and its Area.
    int expected = !only ? 2 + 3 * n : count == 0 ? 1 : 2 + 2 * count;
    void Measure()
    {
        var comparison = reflection ? ReflectionInspection.CompareStructure(before, after) : before.CompareStructure(after);
        var view = comparison.Project(changesOnly: only);
        int rows = 0;
        foreach (var _ in view.EnumerateRows()) rows++;
        if (view.Changes.Count != count || rows != expected)
            throw new InvalidOperationException($"Expected {count} changes and {expected} rows, got {view.Changes.Count} and {rows}.");
    }

    for (int i = 0; i < iterations; i++) Measure();
    double[] times = new double[batches];
    long[] bytes = new long[batches];
    for (int i = 0; i < batches; i++)
    {
        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int j = 0; j < iterations; j++) Measure();
        times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
        bytes[i] = (GC.GetAllocatedBytesForCurrentThread() - startBytes) / iterations;
    }
    Console.WriteLine($"| {reflection} | {count} | {only} | {expected} | {times.Order().ElementAt(batches / 2):F2} | {bytes.Order().ElementAt(batches / 2)} |");
}

[GenerateInspection]
public sealed record Run(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, int Area);
