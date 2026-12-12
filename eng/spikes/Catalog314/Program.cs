using StructuralInspection;

Console.WriteLine("depth generated fields create_B open_path_B prepare_restore_B change");
Probe(8, () => Root8.CreateFieldCatalog(), v => new Root8(Level8.Tree(v)));
Probe(10, () => Root10.CreateFieldCatalog(), v => new Root10(Level10.Tree(v)));
Probe(12, () => Root12.CreateFieldCatalog(), v => new Root12(Level12.Tree(v)));
Probe(14, () => Root14.CreateFieldCatalog(), v => new Root14(Level14.Tree(v)));
#if !BASELINE
Probe(18, () => Root18.CreateFieldCatalog(), v => new Root18(Level18.Tree(v)));
Probe(20, () => Root20.CreateFieldCatalog(), v => new Root20(Level20.Tree(v)));
Probe(24, () => Root24.CreateFieldCatalog(), v => new Root24(Level24.Tree(v)));
Probe(30, () => Root30.CreateFieldCatalog(), v => new Root30(Level30.Tree(v)));
#endif
static void Probe<T>(int depth, Func<FieldCatalog<T>> generate, Func<int,T> tree)
{
    foreach (var generated in new[] { true, false })
    {
        FieldCatalog<T> Create() => generated ? generate() : ReflectionInspection.CreateFieldCatalog<T>(new("tree"));
        string last = "auto:m:Node/" + string.Concat(Enumerable.Repeat("m:Right/", depth)) + "m:Value";
        if (depth == 30)
        {
            try { _ = Create(); throw new InvalidOperationException("overflow accepted"); }
            catch (NotSupportedException ex) { Console.WriteLine($"{depth} {generated} {ex.Message}"); }
            continue;
        }
        _ = Create();
        long start = GC.GetAllocatedBytesForCurrentThread();
        var catalog = Create();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
#if BASELINE
        Console.WriteLine($"{depth} {generated} {catalog.Fields.Count} {bytes} - - -");
#else
        if (catalog.Fields.Count != 3L*(1L<<depth)-1 || catalog.Fields[^1].Reference.FieldId.Value != last) throw new InvalidOperationException();
        start = GC.GetAllocatedBytesForCurrentThread();
        var current = catalog.GetChildren().Single();
        for (int i = 0; i < depth; i++)
        {
            var pair = catalog.GetChildren(current.Reference).ToArray();
            if (pair.Length != 2 || pair[1].Parent != current.Reference) throw new InvalidOperationException();
            current = pair[1];
        }
        var leaf = catalog.GetChildren(current.Reference).Single();
        if (leaf.Reference.FieldId.Value != last || catalog.GetChildren(leaf.Reference).Any()) throw new InvalidOperationException();
        long navigate = GC.GetAllocatedBytesForCurrentThread() - start;
        start = GC.GetAllocatedBytesForCurrentThread();
        var reference = new FieldReference(catalog.Id, new(last));
        var selection = catalog.Restore(catalog.Prepare(new FieldSelection(reference)).Export());
        var size = GC.GetAllocatedBytesForCurrentThread() - start;
        var before = tree(3);
        var after = tree(7);
        var compare = selection.CompareStructure(before, after);
        var change = compare.Changes.Single();
        if (change is not Change.Modified { Before: InspectionNode.Scalar { Value: 3 }, After: InspectionNode.Scalar { Value: 7 } }
            || !catalog.TryGetField(change, out var field) || field.Reference != reference)
            throw new InvalidOperationException();
        Console.WriteLine($"{depth} {generated} {catalog.Fields.Count} {bytes} {navigate} {size} 1");
#endif
    }
}
[GenerateFieldCatalog("tree")] public sealed partial record Root8(Level8 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root10(Level10 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root12(Level12 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root14(Level14 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root18(Level18 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root20(Level20 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root24(Level24 Node);
[GenerateFieldCatalog("tree")] public sealed partial record Root30(Level30 Node);
public sealed record Level0(int Value) { internal static Level0 Tree(int v) => new(v); }
public sealed record Level1(Level0 Left, Level0 Right) { internal static Level1 Tree(int v) { var child = Level0.Tree(v); return new(child, child); } }
public sealed record Level2(Level1 Left, Level1 Right) { internal static Level2 Tree(int v) { var child = Level1.Tree(v); return new(child, child); } }
public sealed record Level3(Level2 Left, Level2 Right) { internal static Level3 Tree(int v) { var child = Level2.Tree(v); return new(child, child); } }
public sealed record Level4(Level3 Left, Level3 Right) { internal static Level4 Tree(int v) { var child = Level3.Tree(v); return new(child, child); } }
public sealed record Level5(Level4 Left, Level4 Right) { internal static Level5 Tree(int v) { var child = Level4.Tree(v); return new(child, child); } }
public sealed record Level6(Level5 Left, Level5 Right) { internal static Level6 Tree(int v) { var child = Level5.Tree(v); return new(child, child); } }
public sealed record Level7(Level6 Left, Level6 Right) { internal static Level7 Tree(int v) { var child = Level6.Tree(v); return new(child, child); } }
public sealed record Level8(Level7 Left, Level7 Right) { internal static Level8 Tree(int v) { var child = Level7.Tree(v); return new(child, child); } }
public sealed record Level9(Level8 Left, Level8 Right) { internal static Level9 Tree(int v) { var child = Level8.Tree(v); return new(child, child); } }
public sealed record Level10(Level9 Left, Level9 Right) { internal static Level10 Tree(int v) { var child = Level9.Tree(v); return new(child, child); } }
public sealed record Level11(Level10 Left, Level10 Right) { internal static Level11 Tree(int v) { var child = Level10.Tree(v); return new(child, child); } }
public sealed record Level12(Level11 Left, Level11 Right) { internal static Level12 Tree(int v) { var child = Level11.Tree(v); return new(child, child); } }
public sealed record Level13(Level12 Left, Level12 Right) { internal static Level13 Tree(int v) { var child = Level12.Tree(v); return new(child, child); } }
public sealed record Level14(Level13 Left, Level13 Right) { internal static Level14 Tree(int v) { var child = Level13.Tree(v); return new(child, child); } }
public sealed record Level15(Level14 Left, Level14 Right) { internal static Level15 Tree(int v) { var child = Level14.Tree(v); return new(child, child); } }
public sealed record Level16(Level15 Left, Level15 Right) { internal static Level16 Tree(int v) { var child = Level15.Tree(v); return new(child, child); } }
public sealed record Level17(Level16 Left, Level16 Right) { internal static Level17 Tree(int v) { var child = Level16.Tree(v); return new(child, child); } }
public sealed record Level18(Level17 Left, Level17 Right) { internal static Level18 Tree(int v) { var child = Level17.Tree(v); return new(child, child); } }
public sealed record Level19(Level18 Left, Level18 Right) { internal static Level19 Tree(int v) { var child = Level18.Tree(v); return new(child, child); } }
public sealed record Level20(Level19 Left, Level19 Right) { internal static Level20 Tree(int v) { var child = Level19.Tree(v); return new(child, child); } }
public sealed record Level21(Level20 Left, Level20 Right) { internal static Level21 Tree(int v) { var child = Level20.Tree(v); return new(child, child); } }
public sealed record Level22(Level21 Left, Level21 Right) { internal static Level22 Tree(int v) { var child = Level21.Tree(v); return new(child, child); } }
public sealed record Level23(Level22 Left, Level22 Right) { internal static Level23 Tree(int v) { var child = Level22.Tree(v); return new(child, child); } }
public sealed record Level24(Level23 Left, Level23 Right) { internal static Level24 Tree(int v) { var child = Level23.Tree(v); return new(child, child); } }
public sealed record Level25(Level24 Left, Level24 Right) { internal static Level25 Tree(int v) { var child = Level24.Tree(v); return new(child, child); } }
public sealed record Level26(Level25 Left, Level25 Right) { internal static Level26 Tree(int v) { var child = Level25.Tree(v); return new(child, child); } }
public sealed record Level27(Level26 Left, Level26 Right) { internal static Level27 Tree(int v) { var child = Level26.Tree(v); return new(child, child); } }
public sealed record Level28(Level27 Left, Level27 Right) { internal static Level28 Tree(int v) { var child = Level27.Tree(v); return new(child, child); } }
public sealed record Level29(Level28 Left, Level28 Right) { internal static Level29 Tree(int v) { var child = Level28.Tree(v); return new(child, child); } }
public sealed record Level30(Level29 Left, Level29 Right) { internal static Level30 Tree(int v) { var child = Level29.Tree(v); return new(child, child); } }
