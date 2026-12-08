using StructuralInspection;
using ValueCollections;

internal static class PersistentPathBenchmarks
{
    internal static void Run(int rounds, Func<Func<int>, (double Us, double Bytes)> measure)
    {
        Console.WriteLine();
        Console.WriteLine("## Persistent path spike");
        Console.WriteLine("| Depth | Operation | ValueStack µs | Parent-linked µs | ValueStack B | Parent-linked B |");
        Console.WriteLine("|---:|---|---:|---:|---:|---:|");
        foreach (int depth in new[] { 4, 32, 256 })
        {
            PathSegment[] segments = Enumerable.Range(0, depth).Select(i => (PathSegment)new StructuralInspection.Index(i)).ToArray();
            ValueStack<PathSegment> BuildStack()
            {
                var result = ValueStack<PathSegment>.Empty;
                foreach (var segment in segments)
                    result = result.Push(segment);
                return result;
            }
            PersistentInspectionPath BuildPath() => PersistentInspectionPath.Create(segments);

            var stack = BuildStack();
            var path = BuildPath();
            var otherStack = BuildStack();
            var otherPath = BuildPath();
            if (!stack.SequenceEqual(path.LeafFirst()) ||
                !stack.Reverse().SequenceEqual(path) ||
                !stack.Equals(otherStack) || !path.Equals(otherPath))
                throw new InvalidOperationException("Path spike mismatch.");

            Compare("Build", () => Keep(BuildStack(), depth), () => Keep(BuildPath(), depth));
            Compare("LeafFirst", () => Sum(stack), () => Sum(path.LeafFirst()));
            Compare("RootFirst", () => Sum(stack.Reverse()), () => Sum(path));
            Compare("Equals", () => stack.Equals(otherStack) ? 1 : 0, () => path.Equals(otherPath) ? 1 : 0);
            Compare("Hash", stack.GetHashCode, path.GetHashCode);

            void Compare(string operation, Func<int> baseline, Func<int> candidate)
            {
                for (int i = 0; i < 20; i++) { _ = baseline(); _ = candidate(); }
                var a = new (double Us, double Bytes)[rounds];
                var b = new (double Us, double Bytes)[rounds];
                for (int i = 0; i < rounds; i++)
                {
                    if ((i & 1) == 0) { a[i] = measure(baseline); b[i] = measure(candidate); }
                    else { b[i] = measure(candidate); a[i] = measure(baseline); }
                }
                Console.WriteLine(FormattableString.Invariant($"| {depth} | {operation} | {Median(a.Select(x => x.Us)):F2} | {Median(b.Select(x => x.Us)):F2} | {Median(a.Select(x => x.Bytes)):F0} | {Median(b.Select(x => x.Bytes)):F0} |"));
            }
        }

        double Median(IEnumerable<double> values) => values.Order().ElementAt(rounds / 2);
    }

    private static int Keep<T>(T value, int count)
    {
        GC.KeepAlive(value);
        return count;
    }

    private static int Sum(IEnumerable<PathSegment> segments)
    {
        int sum = 0;
        foreach (var segment in segments)
            sum = unchecked(sum * 31 + ((StructuralInspection.Index)segment).Position);
        return sum;
    }
}
