using StructuralInspection;
using ValueCollections;

internal static class SharedKernelBenchmarks
{
    internal static void Run(int size, int rounds, Func<Func<int>, (double Us, double Bytes)> measure)
    {
        Console.WriteLine();
        Console.WriteLine("## Typed scalar array comparison kernel spike (v2 direct array baseline)");
        Console.WriteLine("| Scenario | Operation | Existing µs | Candidate µs | Existing B | Candidate B |");
        Console.WriteLine("|---|---|---:|---:|---:|---:|");
        foreach (var scenario in new[] { "none", "first", "last", "all" })
        {
            var before = Enumerable.Range(0, size).ToArray();
            var after = before.Select((v, i) => scenario == "all" || scenario == "first" && i == 0 || scenario == "last" && i == size - 1 ? -v - 1 : v).ToArray();
            var path = ValueStack<PathSegment>.Empty;
            static ValueTree Inspect(int value) => Scalar.Create(value);
            IEnumerable<Change> Existing() => InspectionRuntime.DiffScalarSequence(before, after, path, Inspect);
            IEnumerable<Change> Candidate() => ScalarArrayComparison.Diff(before, after, path, Inspect, Inspect);
            var expected = scenario == "all" ? size : scenario == "none" ? 0 : 1;
            if (Existing().Count() != expected || Candidate().Count() != expected ||
                !Existing().SequenceEqual(Candidate()))
                throw new InvalidOperationException("Scalar kernel mismatch.");
            Compare("Any", () => Existing().Any() ? 1 : 0, () => Candidate().Any() ? 1 : 0);
            Compare("Enumerate", () => Count(Existing()), () => Count(Candidate()));
            Compare("Full", () => Existing().ToArray().Length, () => Candidate().ToArray().Length);

            void Compare(string operation, Func<int> existing, Func<int> candidate)
            {
                for (int i = 0; i < 20; i++) { _ = existing(); _ = candidate(); }
                var a = new (double Us, double Bytes)[rounds];
                var b = new (double Us, double Bytes)[rounds];
                for (int i = 0; i < rounds; i++)
                {
                    if ((i & 1) == 0) { a[i] = measure(existing); b[i] = measure(candidate); }
                    else { b[i] = measure(candidate); a[i] = measure(existing); }
                }
                Console.WriteLine(FormattableString.Invariant($"| {scenario} | {operation} | {Median(a.Select(x => x.Us)):F2} | {Median(b.Select(x => x.Us)):F2} | {Median(a.Select(x => x.Bytes)):F0} | {Median(b.Select(x => x.Bytes)):F0} |"));
            }
        }

        double Median(IEnumerable<double> values) => values.Order().ElementAt(rounds / 2);
    }

    private static int Count(IEnumerable<Change> changes)
    {
        int count = 0;
        foreach (var change in changes) { GC.KeepAlive(change); count++; }
        return count;
    }
}
