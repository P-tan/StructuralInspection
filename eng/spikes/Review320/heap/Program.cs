using System.Globalization;
using System.Runtime.CompilerServices;
using StructuralInspection;

const int width = 512;
var groups = Sheet.Fields.Groups;
var rows = groups.All().Rows;
Row.Direct = args[0] == "direct";
var source = Sheet.CreateFieldCatalog();
var catalog = args[0] is "direct" or "base" ? source : source.ExtendElement(rows.Reference,
    Calculated.CreateFieldCatalog(), (Row row) => row.Map());
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
Console.WriteLine($".NET {Environment.Version} {System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier}");
Console.WriteLine("rows mode changes keys maps total raw unused compare_B live_B render1_B render2_B liveAfterRender_B changesOnly_B");
foreach (int count in new[] { 4, int.Parse(args[1]) })
{
    string mode = args[0] switch { "direct" => "all", "base" => "raw", _ => args[0] };
    FieldSelection field = Row.Direct || mode == "raw" ? rows.All().Area :
        new FieldSelection(Calculated.Fields.Total.Reference, ElementSelector.All(groups.Reference),
            mode == "key" ? ElementSelector.ByKey(rows.Reference, width) : ElementSelector.All(rows.Reference));
    var selection = catalog.Prepare(field);
    Sheet Make(bool after) => new(Enumerable.Range(0, count).Select(g => new Group(100 + g,
        Enumerable.Range(1, width).Select(i => new Row(i,
            100000 + width * g + i + (after && g % 4 == 0 && (i == width || i == 1) ? 1 : 0))).ToArray())).ToArray());
    var left = Make(false);
    var right = Make(true);
    long baseline = GC.GetTotalMemory(true);
    var result = Run(selection, left, right, baseline, count, mode, context, out var retained);
    long changesOnly = GC.GetTotalMemory(true) - baseline;
    GC.KeepAlive(left);
    GC.KeepAlive(right);
    GC.KeepAlive(selection);
    GC.KeepAlive(retained);
    if (count > 4) Console.WriteLine($"{width * count} {args[0]} {count / 4 * (mode == "key" ? 1 : 2)} {result} {changesOnly}");
}

[MethodImpl(MethodImplOptions.NoInlining)]
static string Run(PreparedFieldSelection<Sheet> selection, Sheet left, Sheet right, long baseline,
    int count, string mode, PresentationContext context, out Change[] retained)
{
    long start = GC.GetAllocatedBytesForCurrentThread();
    var diff = selection.CompareStructure(left, right);
    if (!diff.HasChanges) throw new InvalidOperationException("差分なし");
    var changes = retained = diff.Changes.ToArray();
    long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
    long live = GC.GetTotalMemory(true) - baseline;
    if (count > 4)
    {
        Console.WriteLine($"ready {live}");
        _ = Console.ReadLine();
    }
    var expected = new HashSet<(int Group, int Row)>();
    for (int g = 0; g < count; g += 4)
    {
        expected.Add((100 + g, width));
        if (mode != "key") expected.Add((100 + g, 1));
    }
    int factor = mode == "raw" ? 1 : 3;
    foreach (var change in changes)
    {
        var keys = change.Path.OfType<PathSegment.Key>().Select(key => (int)key.Value!).ToArray();
        if (keys.Length != 2 || !expected.Remove((keys[0], keys[1]))) throw new InvalidOperationException("変更キー");
        int old = (100000 + width * (keys[0] - 100) + keys[1]) * factor;
        if (change is not Change.Modified { Before: InspectionNode.Scalar { Value: int b },
            After: InspectionNode.Scalar { Value: int a } } || b != old || a != old + factor)
            throw new InvalidOperationException("変更前後の値");
    }
    if (expected.Count != 0) throw new InvalidOperationException("差分の取りこぼし");
    var reads = Check(left, right, mode);
    var render = Render(diff, context, factor, count, mode);
    long liveAfter = GC.GetTotalMemory(true) - baseline;
    if (!diff.Changes.SequenceEqual(changes) || Check(left, right, mode) != reads)
        throw new InvalidOperationException("再利用時に差分または評価回数が変化");
    GC.KeepAlive(diff);
    return $"{reads.Keys} {reads.Maps} {reads.Total} {reads.Raw} {reads.Unused} {allocated} {live} {render.First} {render.Second} {liveAfter}";
}

[MethodImpl(MethodImplOptions.NoInlining)]
static (long First, long Second) Render(Comparison diff, PresentationContext context, int factor, int count, string mode)
{
    long start = GC.GetAllocatedBytesForCurrentThread();
    var projection = diff.Project();
    string md = projection.RenderMarkdown(context);
    string html = projection.RenderHtml(context);
    long middle = GC.GetAllocatedBytesForCurrentThread();
    if (projection.RenderMarkdown(context) != md || projection.RenderHtml(context) != html)
        throw new InvalidOperationException("再表示で出力が変化");
    long end = GC.GetAllocatedBytesForCurrentThread();
    for (int g = 0; g < count; g += 4)
    foreach (int i in new[] { 1, width })
    {
        string value = ((100000 + g * width + i + 1) * factor).ToString(CultureInfo.InvariantCulture);
        bool visible = i == width || mode != "key";
        if (md.Contains(value) != visible || html.Contains(value) != visible)
            throw new InvalidOperationException("表示対象の不一致");
    }
    return (middle - start, end - middle);
}

static (int Keys, int Maps, int Total, int Raw, int Unused) Check(Sheet left, Sheet right, string mode)
{
    int keys = 0, maps = 0, total = 0, raw = 0, unused = 0;
    foreach (var sheet in new[] { left, right })
    foreach (var group in sheet.Groups)
    foreach (var row in group.Rows)
    {
        int selected = mode == "all" || (mode == "key" && row.Number == width) ? 1 : 0;
        if (row.Total != selected || row.Maps != selected || row.Raw != (mode == "raw" ? 1 : 0) || row.Unused != 0)
            throw new InvalidOperationException($"{mode} {group.Id}/{row.Number}: map={row.Maps} total={row.Total} raw={row.Raw} unused={row.Unused}");
        keys += row.Keys;
        maps += row.Maps;
        total += row.Total;
        raw += row.Raw;
        unused += row.Unused;
    }
    return (keys, maps, total, raw, unused);
}

[GenerateFieldCatalog("sheet", TypedFields = true)]
public sealed partial record Sheet(IReadOnlyList<Group> Groups);
public sealed record Group([property: InspectionKey] int Id, IReadOnlyList<Row> Rows);
public sealed class Row(int id, int value)
{
    internal int Number => id;
    internal int Value => value;
    internal int Keys, Maps, Total, Raw, Unused;
    [InspectionKey]
    public int Id { get { Keys++; return id; } }
    internal static bool Direct;
    public int Area { get { if (Direct) return Map().Total; Raw++; return value; } }
    internal Calculated Map() { Maps++; return new(this); }
}

[GenerateFieldCatalog("calc", TypedFields = true)]
public sealed partial class Calculated(Row row)
{
    public int Total { get { row.Total++; return row.Value * 3; } }
    public int Unused { get { row.Unused++; return row.Value * 5; } }
}
