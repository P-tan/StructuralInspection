using System.Diagnostics;
using System.Globalization;
using StructuralInspection;

Console.WriteLine("# v4 lazy boundary feasibility (not production API)");
Console.WriteLine("Runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
Console.WriteLine("OS: " + System.Runtime.InteropServices.RuntimeInformation.OSDescription);
Console.WriteLine("CPUs: " + Environment.ProcessorCount);
Console.WriteLine("| N | Scenario | Stage | Median us | B/op | Getter calls/op | Result |");
Console.WriteLine("|---:|---|---|---:|---:|---:|---:|");

foreach (int n in new[] { 1024, 8192 })
foreach (bool added in new[] { true, false })
{
    var before = new ProbeRoot(added ? [] : [new ProbeBatch(1, MakeSamples(n, false))]);
    var after = new ProbeRoot([new ProbeBatch(1, MakeSamples(n, !added))]);
    var b = before.Inspect();
    var a = after.Inspect();
    var comparison = b.Compare(a);
    if (comparison.Changes.Count != 1 ||
        (added ? comparison.Changes[0] is not Change.Added : comparison.Changes[0] is not Change.Modified))
        throw new InvalidOperationException("Unexpected change.");
    var projected = comparison.Project();
    var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
    int expected = CountCollapsed(ProjectionSource.From(comparison));
    if (added && expected != 3)
        throw new InvalidOperationException("Unexpected boundary path.");

    // On the materialized baseline, collapse can avoid only subsequent
    // traversal/formatting. It cannot undo the eager projection work.
    Report("Inspect pair", () =>
    {
        var left = before.Inspect();
        var right = after.Inspect();
        GC.KeepAlive(left);
        GC.KeepAlive(right);
        return 2;
    });
    Report("Direct Diff all", () => before.Diff(after).Count());
    Report("Domain Compare", () => before.Compare(after).Changes.Count);
    Report("Snapshot Compare", () => b.Compare(a).Changes.Count);
    Report("Project changes", () =>
    {
        var p = comparison.Project();
        GC.KeepAlive(p);
        return p.Changes.Count;
    });
    Report("Project + collapsed traversal", () => CountProjectedCollapsed(comparison.Project().After!));
    Report("Existing projected collapsed traversal", () => CountProjectedCollapsed(projected.After!));
    Report("Existing projected expanded formatting", () => Format(projected.After!, context));
    // Lower bound for an alternative: stop traversing the existing alignment
    // at event boundaries. No ProjectionRule, visibility, names, or formatting
    // implementation. DO NOT claim this is a feature-equivalent renderer.
    Report("Pruned source walk (lower bound)", () =>
        CountCollapsed(ProjectionSource.From(comparison)));

    void Report(string name, Func<int> action)
    {
        for (int i = 0; i < 5; i++) _ = action();
        int iterations = 1;
        while (iterations < 4096)
        {
            var start = Stopwatch.GetTimestamp();
            for (int i = 0; i < iterations; i++) _ = action();
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 20) break;
            iterations *= 2;
        }

        var samples = new (double Us, double Bytes, double Calls, int Result)[7];
        for (int sample = 0; sample < samples.Length; sample++)
        {
            ProbeCounter.Reads = 0;
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            int result = 0;
            for (int i = 0; i < iterations; i++) result = action();
            double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
            samples[sample] = (us, (GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)iterations,
                ProbeCounter.Reads/(double)iterations, result);
        }
        Console.WriteLine(FormattableString.Invariant(
            $"| {n} | {(added ? "added" : "sparse")} | {name} | {samples.Select(x=>x.Us).Order().ElementAt(3):F3} | {samples.Select(x=>x.Bytes).Order().ElementAt(3):F0} | {samples[0].Calls:F0} | {samples[0].Result} |"));
    }
}

static ProbeSample[] MakeSamples(int n, bool changeLast)
    => Enumerable.Range(0, n).Select(i=>new ProbeSample(changeLast && i == n-1 ? -1 : i)).ToArray();

static int CountCollapsed(ProjectionSource source)
{
    if (source.DirectChange is Change.Added or Change.Removed ||
        source.IsBoundary)
        return 1;
    return 1 + source.EnumerateChildren(changesOnly:true).Sum(CountCollapsed);
}

static int CountProjectedCollapsed(ProjectedNode node)
{
    if (node.DirectChange is Change.Added or Change.Removed || node.Source.IsBoundary)
        return 1;
    return 1 + node.Children.Sum(CountProjectedCollapsed);
}

static int Format(ProjectedNode node, PresentationContext context)
    => node.GetDisplayName(context).Length +
        (node.GetDisplayValue(context)?.Length ?? 0) +
        node.Children.Sum(child=>Format(child,context));

[GenerateInspection]
public sealed record ProbeRoot(IReadOnlyList<ProbeBatch> Batches);
public sealed record ProbeBatch([property: InspectionKey] int Id, IReadOnlyList<ProbeSample> Samples);
public sealed class ProbeSample(double value)
{
    public double Value
    {
        get
        {
            ProbeCounter.Reads++;
            return value;
        }
    }
}

internal static class ProbeCounter
{
    internal static long Reads;
}
