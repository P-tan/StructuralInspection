using StructuralInspection;

// 入力の循環を作る親へのリンクは比較契約から除外する。
static Part Chain(int count, int last)
{
    Part child = new(count, last);
    for (int id = count - 1; id > 0; --id)
    {
        var parent = new Part(id, 0) { Children = [child] };
        child.Parent = parent;
        child = parent;
    }
    return child;
}

foreach (var reflection in new[] { false, true })
{
    foreach (int n in new[] { 1, 127, 128, 129 })
    {
        var source = Chain(n, 1);
        var next = Chain(n, 2);
        var tree = reflection ? ReflectionInspection.Inspect(source) : source.Inspect();
        var result = reflection ? ReflectionInspection.CompareStructure(source, next) : source.CompareStructure(next);
        bool Expand(Action action)
        {
            try { action(); return true; }
            catch (InvalidOperationException ex) when (ex.Message == "Inspection depth limit exceeded.") { return false; }
        }
        bool treeOk = Expand(() =>
        {
            if (tree.EnumerateNodes().Count() != 4 * n) throw new Exception("unexpected tree size");
        });
        bool diffOk = Expand(() =>
        {
            if (result.Changes.Single() is not Change.Modified
                { Before: InspectionNode.Scalar { Value: 1 }, After: InspectionNode.Scalar { Value: 2 } })
                throw new Exception("unexpected comparison");
        });
        Console.WriteLine($"reflection={reflection} parts={n} inspect={treeOk} compare={diffOk}");
        if (treeOk != (n <= 128) || diffOk != treeOk) throw new Exception("unexpected depth boundary");
    }
}

[GenerateInspection]
public sealed partial class Part(int id, int value)
{
    [InspectionKey] public int Id { get; } = id;
    public int Value { get; } = value;
    public IReadOnlyList<Part> Children { get; init; } = [];
    [InspectionIgnore] public Part? Parent { get; set; }
}
