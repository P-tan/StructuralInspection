using System.Diagnostics;
using System.Runtime.CompilerServices;
using StructuralInspection;
#if SI_SCOPED_ROWS
using TypedSpike;
#endif

internal static class Program
{
#if !SI_TYPED_FIELDS
    private static class Manual
    {
        public static readonly FieldReference Amount = new(new("runtime"), new("auto:m:Amount"));
    }
#endif

    // Measure only the first selection, before catalog construction or validation.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T First<T>(Func<T> select, out long bytes)
    {
        long start = GC.GetAllocatedBytesForCurrentThread();
        var result = select();
        bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        return result;
    }

    public static void Main(string[] args)
    {
#if SI_TYPED_FIELDS
        var first = First(static () => Model.Fields.Amount.Select(), out var coldBytes);
#else
        var first = First(static () => new FieldSelection(Manual.Amount), out var coldBytes);
#endif

        var catalog = Model.CreateFieldCatalog();
        var before = new Model { Amount = 7 };
        var after = new Model { Amount = 9 };
        var prepared = catalog.Prepare(first);
        var expected = new FieldReference(new("runtime"), new("auto:m:Amount"));
        var saved = prepared.Export().Selections.Single();
        if (catalog.Fields.Count != int.Parse(args[0]) || saved.Reference != expected || saved.Bindings.Count != 0 ||
            prepared.Read(after).Single() is not FieldValue.Present { Scalar.Value: 9 } value ||
            value.Path is not { Count: 1, LastSegment: PathSegment.Member { Id: "Amount" } } ||
            prepared.Compare(before, after).Changes.Single() is not Change.Modified
                { Before: InspectionNode.Scalar { Value: 7 }, After: InspectionNode.Scalar { Value: 9 } } change ||
            !change.Path.Equals(value.Path) || prepared.Compare(before, new Model { Amount = 7 }).HasChanges)
            throw new InvalidOperationException("Unexpected selection, value or change.");

        Console.WriteLine(coldBytes);
#if SI_TYPED_FIELDS
        Measure(() => catalog.Prepare(Model.Fields.Amount.Select()));
#else
        Measure(() => catalog.Prepare(new FieldSelection(Manual.Amount)));
#endif
        Measure(() => prepared.Read(after).Single());
        Measure(() => prepared.Compare(before, after).Changes.Single());
    }

    private static void Measure(Func<object> operation)
    {
        const int iterations = 512;
        for (int i = 0; i < 64; i++) GC.KeepAlive(operation());
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < iterations; i++) GC.KeepAlive(operation());
        double time = Stopwatch.GetElapsedTime(start).TotalNanoseconds;
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Console.WriteLine($"{bytes / iterations} {Math.Round(time / iterations)}");
    }
}
