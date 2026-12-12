#if SI_SCOPED_ROWS
using TypedSpike;
#endif
using System.Globalization;
using System.Text.Json;
using StructuralInspection;

// 1. 分析メソッドに帳票専用の列を加える。試料を開く前に選択画面を作れる。
var methods = Method.CreateFieldCatalog();
var calculated = PeakResult.CreateFieldCatalog();
var peaks = Method.Fields.Peaks;
var catalog = methods.ExtendElement(peaks.Reference, calculated, (Peak peak) => new PeakResult(peak));
var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
foreach (var field in catalog.Fields.Where(f => f.Kind == FieldKind.Scalar))
    Console.WriteLine($"{field.GetDisplayName(context)}  {field.ValueType}");

// 2. 画面で選んだピーク ID と列。実際の画面では各列の FieldDefinition.Reference を使う。
var row = peaks.ByKey(7);
var corrected = PeakResult.Fields.CorrectedArea;
#if SI_SCOPED_ROWS
var selected = catalog.Prepare(peaks.Area.Select(row), new FieldSelection(corrected.Reference, row.Binding));
#elif SI_BOUND_ROWS
var selected = catalog.Prepare(row.Area, corrected.Select(row.Binding));
#else
var selected = catalog.Prepare(peaks.Area.Select(row), corrected.Select(row));
#endif

// 3. アプリの設定に保存。JSON の読み書きはアプリ側の一例。
string json = JsonSerializer.Serialize(selected.Export());
var snapshot = JsonSerializer.Deserialize<FieldSelectionSnapshot>(json)!;

// 4. 後日読み込んだ設定を確認する。無効な選択があればまとめて画面に返す。
PreparedFieldSelection<Method> report;
try
{
    report = catalog.Restore(snapshot);
}
catch (FieldSelectionRestoreException error)
{
    foreach (var problem in error.Errors)
        Console.Error.WriteLine($"{problem.SelectionIndex} {problem.Reference} {problem.Message}");
    return 1;
}

// 5. ID 7 が移動し、面積は同じまま補正係数が変わった。ID 8 の変更は対象外。
var before = new Method([new Peak(7, 100m, 1.0m), new Peak(8, 50m, 1m)]);
var after = new Method([new Peak(8, 60m, 1m), new Peak(7, 100m, 1.2m)]);
foreach (var value in report.Read(after))
    Console.WriteLine(value switch
    {
        FieldValue.Present item => item.Scalar.GetDisplayValue(context),
        FieldValue.Missing => "対象のピークなし",
        FieldValue.NullAncestor => "ピーク一覧なし",
        _ => throw new NotSupportedException()
    });

var comparison = report.Compare(before, after);
var view = comparison.Project();
string markdown = view.RenderMarkdown(context);
string html = view.RenderHtml(context);
Console.WriteLine(markdown);
if (comparison.Changes.Single() is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 100m }, After: InspectionNode.Scalar { Value: 120m } } ||
    !markdown.Contains("120") || !html.Contains("120"))
    throw new InvalidOperationException("補正後面積の変更 1 件を期待しています。");
return 0;

#if SI_SCOPED_ROWS
[TypedSpike.GenerateTypedFields]
#endif
[GenerateFieldCatalog("method")]
public sealed partial record Method([property: FieldId("peaks")] IReadOnlyList<Peak>? Peaks);
public sealed record Peak([property: InspectionKey] int Id, [property: FieldId("area")] decimal Area, decimal Factor);

#if SI_SCOPED_ROWS
[TypedSpike.GenerateTypedFields]
#endif
[GenerateFieldCatalog("analysis")]
public sealed partial class PeakResult(Peak peak)
{
    [FieldId("corrected-area")]
    public decimal CorrectedArea => peak.Area * peak.Factor;
}
