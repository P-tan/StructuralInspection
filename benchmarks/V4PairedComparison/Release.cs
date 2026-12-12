using System.Diagnostics;
using System.Globalization;
using StructuralInspection;

// A fresh comparison for every sample. Preparation is outside the timed region.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int n = 4096;
var before = new Run(Enumerable.Range(0, n).Select(i => new Row(i, i)).ToArray());
var same = new Run(before.Rows.Select(r => r with { }).ToArray());
var after = new Run(before.Rows.Select(r => r with { Value = -r.Value - 1 }).ToArray());
var catalog = Run.CreateFieldCatalog();
var rows = new FieldReference(catalog.Id, new("rows"));
var value = new FieldReference(catalog.Id, new("value"));
var id = new FieldReference(catalog.Id, new("id"));
Sample("keyed-none", () => Count(before.CompareStructure(same)), 0);
Sample("keyed-all", () => Count(before.CompareStructure(after)), n);
var cached = before.CompareStructure(after);
Sample("cached-all", () => Count(cached), n);
foreach (var (name, selector, expected) in new[]
{
    ("ByKey", ElementSelector.ByKey(rows, n - 1), 1),
    ("Where", ElementSelector.Where<int>(rows, id, key => key == n - 1), 1),
    ("All", ElementSelector.All(rows), n)
})
{
    var view = catalog.Prepare(new FieldSelection(value, selector));
    Sample(name, () => Count(view.CompareStructure(before, after)), expected);
}

// A 128-row report with a runtime-defined calculated column and two destinations.
var calculation = FieldCatalog<Row>.Define(new("computed"), b =>
    b.Field(new("corrected"), row => row.Value * 2m));
var extended = catalog.ExtendElement(rows, calculation, (Row row) => row);
var report = extended.Prepare(new FieldSelection(new(calculation.Id, new("corrected")), ElementSelector.All(rows)));
var left = new Run(before.Rows.Take(128).ToArray());
var right = new Run(after.Rows.Take(128).ToArray());
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
if (Count(report.CompareStructure(left, right)) != 128)
    throw new InvalidOperationException("Incorrect number of calculated changes.");
Sample("report-128", () =>
{
    var projection = report.CompareStructure(left, right).Project();
    var markdown = projection.RenderMarkdown(context);
    var html = projection.RenderHtml(context);
    if (!markdown.Contains("-256") || !html.Contains("-256"))
        throw new InvalidOperationException("Missing calculated value.");
    return markdown.Length + html.Length;
}, null);

static int Count(Comparison comparison)
{
    int count = 0;
    foreach (var change in comparison.Changes)
    {
        GC.KeepAlive(change);
        count++;
    }
    return count;
}

static void Sample(string name, Func<int> action, int? expected)
{
    int result = action();
    if (expected.HasValue && expected.Value != result)
        throw new InvalidOperationException($"Unexpected count for {name}.");
    for (int i = 0; i < 5; i++) _ = action();
    int iterations = 1;
    while (iterations < 65536)
    {
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < iterations; i++) _ = action();
        if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 20) break;
        iterations *= 2;
    }
    var times = new double[7];
    var allocated = new double[7];
    for (int round = 0; round < times.Length; round++)
    {
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < iterations; i++)
            if (action() != result) throw new InvalidOperationException($"Unstable result for {name}.");
        times[round] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
        allocated[round] = (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)iterations;
    }
    Console.WriteLine($"{name} {times.Order().ElementAt(3):F3} {allocated.Order().ElementAt(3):F0}");
}

[GenerateInspection, GenerateFieldCatalog("run")]
public sealed partial record Run([property: FieldId("rows")] IReadOnlyList<Row> Rows);
public sealed record Row([property: InspectionKey, FieldId("id")] int Id, [property: FieldId("value")] int Value);
