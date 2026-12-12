using System.Text.Json;
using Chromatography;
using Reports;
using StructuralInspection;

var catalog = Run.CreateFieldCatalog();
var peaks = Run.Fields.Peaks;
var before = new Run([new(2, 10m, "B"), new(1, 90m, "A")], [new(1.5m), new(3m)]);
var after = new Run([new(2, 20m, "B"), new(1, 120m, "A")], [new(1.5m), new(4m)]);
var saved = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "selection-v1.json"));
var snapshot = JsonSerializer.Deserialize<FieldSelectionSnapshot>(saved)!;
var expected = JsonSerializer.SerializeToUtf8Bytes(snapshot);
foreach (var report in new[] { Selections.Report(catalog), catalog.Restore(snapshot) })
{
    if (!JsonSerializer.SerializeToUtf8Bytes(report.Export()).SequenceEqual(expected))
        throw new InvalidOperationException("Saved v1 selection changed.");
    if (Values(report, after) is not [120m, "B", "A", 1.5m])
        throw new InvalidOperationException("Unexpected key, names or flow.");
    var change = report.Compare(before, after).Changes.Single();
    if (change is not Change.Modified { Before: InspectionNode.Scalar { Value: 90m },
            After: InspectionNode.Scalar { Value: 120m } } ||
        !catalog.TryGetField(change, out var field) || field.Reference != peaks.Area.Reference)
        throw new InvalidOperationException("Unexpected changed column.");
}

var large = Selections.LargePeaks(catalog);
if (Values(large, before) is not [] || Values(large, after) is not ["A", 120m] ||
    large.Compare(before, after).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("Threshold crossing lost a side of the comparison.");

var context = PresentationContext.ForCulture(System.Globalization.CultureInfo.InvariantCulture);
var display = catalog.CreatePresentation(peaks.Area.Format((n, c) => n.ToString("F2", c.Culture)));
var matched = peaks.WhereDisplayValue(peaks.Area, context, text => text == "120.00", display);
#if SI_TREE_STRUCT || SI_TREE_EXTENSION
var names = catalog.Prepare(matched.Name);
#else
var names = catalog.Prepare(peaks.Name.Select(matched));
#endif
if (Values(names, before) is not [] || Values(names, after) is not ["A"])
    throw new InvalidOperationException("Formatted search should find only A after the edit.");

// 追加列はモデルの生成後に定義する。行指定を再利用し、対象外のピークを計算しない。
int calls = 0;
var extended = catalog.ExtendElement(peaks.Reference, CalibratedPeak.CreateFieldCatalog(), (Peak peak) =>
{
    if (peak.Id != 1) throw new InvalidOperationException("Unselected peak evaluated.");
    calls++;
    return new CalibratedPeak(peak.Area / 10m);
});
var amount = new FieldSelection(CalibratedPeak.Fields.Amount.Reference, peaks.ByKey(1).Binding);
var comparison = extended.Prepare(amount).Compare(before, after);
if (calls != 0 || comparison.Changes.Single() is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 9m }, After: InspectionNode.Scalar { Value: 12m } } ||
    calls != 2 || !comparison.Project().EnumerateRows().Any() || calls != 2)
    throw new InvalidOperationException("Expected exactly one calculation on each side.");
Console.WriteLine("OK: v1, ByKey, All, ByIndex, Where, WhereDisplayValue, ExtendElement, lazy comparison");

static object?[] Values(PreparedFieldSelection<Run> report, Run run) =>
    report.Read(run).Select(value => ((FieldValue.Present)value).Scalar.Value).ToArray();
