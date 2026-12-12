using System.Globalization;
using StructuralInspection;

// Inputs, definitions and prior phases stay outside each timed operation.
CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
Meter.SelfTest();
if (args is ["--self-test"]) return 0;
if (args is not ([] or ["--strict"])) throw new ArgumentException("Expected --strict or --self-test.");
Meter.Start();
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var catalog = Sheet.CreateFieldCatalog();
var rows = new FieldReference(catalog.Id, new("rows"));
var value = new FieldReference(catalog.Id, new("value"));
var id = new FieldReference(catalog.Id, new("id"));
var selection = new FieldSelection(value, ElementSelector.All(rows));
var all = catalog.Prepare(selection);
var saved = all.Export();
var computed = FieldCatalog<Row>.Define(new("calculation"), b => b.Field(new("total"), r => r.Value * 2m));
FieldCatalog<Sheet> Extend() => catalog.Extend(rows, computed, (Row r) => r);
var extended = Extend();
var original = extended.Prepare(selection);
var report = extended.Prepare(new FieldSelection(new(computed.Id, new("total")), ElementSelector.All(rows)));
var presentation = FieldFormat.For<int>(value, (v, c) => v.ToString(c.Culture));
var positional = FieldCatalog<Sheet>.Define(new("sheet"), b => b.Repeat<Row>(new("rows"), s => s.Rows,
    r => r.Field(new("value"), x => x.Value)));
var dynamicView = Define().Prepare(selection);
var mapped = computed.MapSource<Sheet>(s => s.Rows[0]);

// Constant schema, one selected leaf and one repeat scope.
void Fixed(string name, Func<int> action, long bytes, long units)
    => Meter.Check(name, 1, action, 1, bytes, units);
Fixed("CreateFieldCatalog", () => Observe(Sheet.CreateFieldCatalog()), 512, 2048);
Fixed("Configured.CreateFieldCatalog", () => Observe(Sheet.CreateFieldCatalog(InspectionConfiguration.Empty)), 8192, 24576);
Fixed("Reflection.CreateFieldCatalog", () => Observe(ReflectionInspection.CreateFieldCatalog<Sheet>(catalog.Id)), 10240, 32768);
Fixed("Define", () => Observe(Define()), 18432, 65536);
Fixed("MapSource", () => Observe(computed.MapSource<Sheet>(s => s.Rows[0])), 2048, 8192);
Fixed("Extend.Root", () => Observe(catalog.Extend(mapped, (Sheet s) => s)), 16384, 65536);
Fixed("Extend.Element", () => Observe(Extend()), 16384, 65536);
Fixed("TryGetField.reference", () => catalog.TryGetField(value, out _) ? 1 : 0, 0, 192);
Fixed("Fields.ByKey", () => Observe(Sheet.Fields.Rows.ByKey(7).Value), 512, 1536);
Fixed("Prepare", () => Observe(catalog.Prepare(selection)), 2048, 8192);
Fixed("Export", () => Observe(all.Export()), 640, 4096);
Fixed("Restore", () => Observe(catalog.Restore(saved)), 3072, 12288);
Fixed("CreatePresentation", () => Observe(catalog.CreatePresentation(presentation)), 2048, 6144);

// One repeated binary shape, 8 branching levels, 767 distinct definitions.
// Checking recursion and opening a branch must not expand the full set of paths.
const int definitions = 3 * (1 << 8) - 1;
var definitionTree = BinaryTree.CreateFieldCatalog();
var top = definitionTree.GetChildren().Single().Reference;
Meter.Check("Shared.Default", definitions, () => BinaryTree.CreateFieldCatalog().IsRecursive ? 1 : 0,
    0, 1024, 4096);
Meter.Check("Shared.Create", definitions, () => BinaryTree.CreateFieldCatalog(InspectionConfiguration.Empty).IsRecursive ? 1 : 0,
    0, 196608, 524288);
Meter.Check("Shared.GetChildren", definitions, () => definitionTree.GetChildren(top).Count(), 2, 8192, 24576);
var rightmost = new FieldReference(definitionTree.Id,
    new("auto:m:Node" + string.Concat(Enumerable.Repeat("/m:Right", 8)) + "/m:Value"));
Meter.Check("Shared.Last", definitions, () =>
    definitionTree.TryGetField(rightmost, out var last) && last.ValueType == typeof(int) ? 1 : 0,
    1, 16384, 49152);

// Resolve one edge or the nine ancestors on this path, never its 757 siblings/cousins.
Meter.Check("Shared.GetParent", definitions, () => definitionTree.GetParent(rightmost) is null ? 0 : 1,
    1, 24576, 73728);
Meter.Check("Shared.GetAncestors", definitions, () => definitionTree.GetAncestors(rightmost).Count(),
    9, 98304, 294912);
Meter.Check("Shared.GetDescendants", definitions, () => definitionTree.GetDescendants(maxDepth: 2).Count(),
    3, 16384, 49152);

// Each parent ID carries its full prefix. Bound temporary storage as well as the IDs.
var chain = RecursiveNode.CreateFieldCatalog();
const int levels = 128;
var deep = new FieldReference(chain.Id,
    new("auto:" + string.Concat(Enumerable.Repeat("m:Next/", levels)) + "m:Value"));
Meter.Check("Shared.DeepAncestors", levels, () => chain.GetAncestors(deep).Count(),
    levels, 524288, 4194304);

foreach (int n in new[] { 32, 512 })
{
    var before = new Sheet(Enumerable.Range(0, n).Select(i => new Row(i, i)).ToArray());
    var after = new Sheet(before.Rows.Select(r => r with { Value = -1 - r.Value }).ToArray());
    var same = new Sheet(before.Rows.Select(r => r with { }).ToArray());
    var one = new Sheet([after.Rows[0], .. same.Rows.Skip(1)]);
    var byKey = catalog.Prepare(new FieldSelection(value, ElementSelector.ByKey(rows, n - 1)));
    var byIndex = positional.Prepare(new FieldSelection(value, ElementSelector.ByIndex(rows, n - 1)));
    var where = catalog.Prepare(new FieldSelection(value, ElementSelector.Where<int>(rows, id, k => k == n - 1)));
    var display = catalog.Prepare(new FieldSelection(value, ElementSelector.WhereDisplayValue(rows, id, context, s => s == "0")));

    void Check(string name, Func<int> action, int expected, long bytes, long units)
        => Meter.Check(name, n, action, expected, bytes, units);

    Check("Inspect", () => Observe(before.Inspect()), 1, 640, 1024);
    Check("Reflection.Inspect", () => Observe(ReflectionInspection.Inspect(before)), 1, 768, 1536);
    Check("CompareStructure", () => Observe(before.CompareStructure(after)), 1, 768, 1280);
    Check("Reflection.CompareStructure", () => Observe(ReflectionInspection.CompareStructure(before, after)), 1, 1024, 2048);
    Check("HasChanges.first", () => before.CompareStructure(after).HasChanges ? 1 : 0, 1, 12288 + 96*n, 32768 + 256*n);
    Check("HasChanges.none", () => before.CompareStructure(same).HasChanges ? 1 : 0, 0, 8192 + 144*n, 24576 + 1024*n);
    Check("Changes.none", () => Count(before.CompareStructure(same)), 0, 8192 + 144*n, 24576 + 1024*n);
    Check("Changes.one", () => Count(before.CompareStructure(one)), 1, 12288 + 144*n, 24576 + 1024*n);
    Check("Changes.all", () => Count(before.CompareStructure(after)), n, 12288 + 672*n, 24576 + 2048*n);
    Check("Reflection.Changes", () => Count(ReflectionInspection.CompareStructure(before, after)), n, 12288 + 672*n, 24576 + 2048*n);
    var comparison = before.CompareStructure(after);
    if (Count(comparison) != n) throw new InvalidOperationException();
    // The first key would hide a regression from indexed lookup to linear search.
    var change = comparison.Changes.Last();
    Check("HasChanges.cached", () => comparison.HasChanges ? 1 : 0, 1, 0, 96);
    Check("Changes.cached", () => Count(comparison), n, 48, 192 + 20*n);
    Check("TryGetNode.cached", () => comparison.Before.TryGetNode(change.Path, out _) ? 1 : 0, 1, 160, 512);

    Check("Prepared.Inspect", () => Observe(all.Inspect(before)), 1, 1792, 2048);
    Check("Prepared.CompareStructure", () => Observe(all.CompareStructure(before, after)), 1, 1536, 2048);
    Check("Read.ByIndex", () => Read(byIndex, before), 1, 7168, 8192);
    Check("Read.ByKey", () => Read(byKey, before), 1, 8192 + 48*n, 12288 + 192*n);
    Check("Read.Where", () => Read(where, before), 1, 8192 + 96*n, 24576 + 512*n);
    Check("Read.WhereDisplayValue", () => Read(display, before), 1, 8192 + 1152*n, 32768 + 2560*n);
    Check("Read.All", () => Read(all, before), n, 8192 + 1536*n, 32768 + 2560*n);
    Check("ByKey.Changes", () => Count(byKey.CompareStructure(before, after)), 1, 24576 + 96*n, 65536 + 512*n);
    Check("Where.Changes", () => Count(where.CompareStructure(before, after)), 1, 24576 + 192*n, 65536 + 1536*n);
    Check("Prepared.Changes", () => Count(all.CompareStructure(before, after)), n, 16384 + 672*n, 32768 + 2048*n);
    Check("Dynamic.Changes", () => Count(dynamicView.CompareStructure(before, after)), n, 16384 + 672*n, 32768 + 2048*n);
    Check("Extend.Original.Changes", () => Count(original.CompareStructure(before, after)), n, 16384 + 672*n, 32768 + 2048*n);
    Check("Extend.Computed.Changes", () => Count(report.CompareStructure(before, after)), n, 32768 + 10240*n, 65536 + 16384*n);

    var tree = before.Inspect();
    var sparse = before.CompareStructure(one);
    var full = comparison.Project();
    var single = tree.Project()!;
    _ = sparse.Project();
    Check("Inspect.Project", () => tree.Project()!.EnumerateRows().Count(), 2 + 3*n, 12288 + 2688*n, 32768 + 6144*n);
    Check("Comparison.Project.first", () => before.CompareStructure(one).Project().Changes.Count, 1,
        24576 + 192*n, 49152 + 2048*n);
    Check("Comparison.Project.one", () => sparse.Project().Changes.Count, 1, 8192, 16384 + 256*n);
    Check("Comparison.Project.all", () => comparison.Project().Changes.Count, n, 12288 + 3072*n, 32768 + 7168*n);
    int rowCount = 2 + 2*n;
    Check("EnumerateRows", () => full.EnumerateRows().Count(), rowCount, 2048 + 64*rowCount, 4096 + 384*rowCount);
    var selected = all.CompareStructure(before, after);
    var selectedChange = selected.Changes.First();
    var leaf = selected.Project().EnumerateRows().First(r => r.After?.DirectChange != null).After!;
    Check("TryGetField.change", () => catalog.TryGetField(selectedChange, out _) ? 1 : 0, 1, 0, 384);
    Check("TryGetField.row", () => catalog.TryGetField(leaf, out _) ? 1 : 0, 1, 0, 384);
    Check("GetDisplayValue", () => leaf.GetDisplayValue(context) == "-1" ? 1 : 0, 1, 64, 256);
    Check("GetDisplayName", () => leaf.GetDisplayName(context).Length > 0 ? 1 : 0, 1, 192, 320);
    var keyedRow = full.EnumerateRows().First(r => r.AfterDepth == 2).After!;
    Check("GetDisplayKey", () => keyedRow.GetDisplayKey(context) == "0" ? 1 : 0, 1, 256, 1024);
    Render("Single", 2 + 3*n, () => single.RenderMarkdown(context), () => single.RenderHtml(context),
        w => single.WriteMarkdown(w, context), w => single.WriteHtml(w, context));
    Render("Comparison", rowCount, () => full.RenderMarkdown(context), () => full.RenderHtml(context),
        w => full.WriteMarkdown(w, context), w => full.WriteHtml(w, context));

    // Cross-phase regression: n changed computed values, one projection, two string outputs.
    int Report()
    {
        var view = report.CompareStructure(before, after).Project();
        return view.RenderMarkdown(context).Length + view.RenderHtml(context).Length;
    }
    int characters = Report();
    if (characters < n || characters > 640*n) throw new InvalidOperationException("Unexpected report size.");
    Check("Report", Report, characters, 98304 + 22528*n + 4*characters, 131072 + 65536*n + 8*characters);

    void Render(string kind, int visible, Func<string> markdown, Func<string> html,
        Action<TextWriter> writeMarkdown, Action<TextWriter> writeHtml)
    {
        int bytes = 16384 + (kind == "Single" ? 576 : 1536)*visible;
        int units = 32768 + (kind == "Single" ? 1792 : 4096)*visible;
        void Measure(string format, Func<string> render, Action<TextWriter> write)
        {
            int length = render().Length;
            if (length < visible || length > 256*visible) throw new InvalidOperationException("Unexpected output size.");
            Check(kind + ".Render" + format, () => render().Length, length, bytes + 4*length, units + 8*length);
            var writer = new CountingWriter { NewLine = "\n" };
            Check(kind + ".Write" + format, () =>
            {
                writer.Length = 0;
                write(writer);
                return writer.Length;
            }, length, bytes, units + 8*length);
        }
        Measure("Markdown", markdown, writeMarkdown);
        Measure("Html", html, writeHtml);
    }
}
return Meter.Finish(args is ["--strict"]);

static FieldCatalog<Sheet> Define() => FieldCatalog<Sheet>.Define(new("sheet"), b =>
    b.Repeat<Row, int>(new("rows"), s => s.Rows, r => r.Id, r => r.Field(new("value"), x => x.Value)));

static int Observe(object value) { GC.KeepAlive(value); return 1; }
static int Count(Comparison comparison)
{
    int count = 0;
    foreach (var change in comparison.Changes) { GC.KeepAlive(change); count++; }
    return count;
}
static int Read(PreparedFieldSelection<Sheet> selection, Sheet source)
    => selection.Read(source).Count(v => v is FieldValue.Present);

[GenerateInspection, GenerateFieldCatalog("sheet", TypedFields = true)]
public sealed partial record Sheet([property: FieldId("rows")] IReadOnlyList<Row> Rows);
public sealed record Row([property: InspectionKey, FieldId("id")] int Id, [property: FieldId("value")] int Value);

internal sealed class CountingWriter : TextWriter
{
    public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
    internal int Length { get; set; }
    public override void Write(char value) => Length++;
    public override void Write(string? value) => Length += value?.Length ?? 0;
    public override void WriteLine(string? value) => Length += (value?.Length ?? 0) + NewLine.Length;
}

public sealed record Branch<T>(T Left, T Right);
public sealed record Leaf(int Value);
[GenerateFieldCatalog("binary")]
public sealed partial record BinaryTree(Branch<Branch<Branch<Branch<Branch<Branch<Branch<Branch<Leaf>>>>>>>> Node);

[GenerateFieldCatalog("recursive")]
public sealed partial record RecursiveNode(int Value, RecursiveNode? Next);
