using System.Globalization;
using StructuralInspection;

var before = new Run([new(7, 5), new(8, 2)]);
var after = new Run([new(8, 3), new(7, 6)]);

// 1. 全体の監査には選択や帳票の設定は要らない。
var audit = before.Compare(after);
if (!audit.HasChanges) throw new InvalidOperationException("入力の変更がありません。");

// 2. 装置の列定義だけを実行時に追加。係数の変更で ID は変えない。
var columns = new[] { new Calibration("corrected", 2m), new Calibration("reference", 3m) };
var calibration = FieldCatalog<Peak>.Define(new("calibration"), fields =>
{
    foreach (var column in columns)
        fields.Field(new FieldId(column.Id), peak => peak.Area * column.Factor);
});
var runs = Run.CreateFieldCatalog();
var peaks = Run.Fields.Peaks;
var catalog = runs.ExtendElement(peaks.Reference, calibration, (Peak peak) => peak);

// 3. 利用者が選んだ列と行を保存。次回も元のピーク ID で行を探す。
var corrected = new FieldReference(calibration.Id, new("corrected"));
#if SI_BOUND_ROWS || SI_SCOPED_ROWS
var saved = catalog.Prepare(new FieldSelection(corrected, peaks.ByKey(7).Binding)).Export();
#else
var saved = catalog.Prepare(new FieldSelection(corrected, peaks.ByKey(7))).Export();
#endif
var view = catalog.Restore(saved);
if (view.Read(new Run([])).Single() is not FieldValue.Missing)
    throw new InvalidOperationException("行がないときは欠損を表示します。");

// 4. 一つの測定の帳票と、二つの測定の差分。各結果を複数の出力で再利用できる。
var tree = view.Inspect(after);
var comparison = view.Compare(before, after);
if (comparison.Changes.Single() is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 10m }, After: InspectionNode.Scalar { Value: 12m } })
    throw new InvalidOperationException("選択したピークの補正値だけが比較対象です。");

var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var settings = new RenderConfiguration { Presentation = catalog.CreatePresentation(
    FieldFormat.For<decimal>(corrected, (n, c) => n.ToString("F2", c.Culture))) };
var report = tree.RenderHtml(context, settings);
var projected = comparison.Project();
var changes = projected.RenderMarkdown(context, settings);
if (!report.Contains("12.00") || !changes.Contains("10.00") ||
    !projected.RenderHtml(context, settings).Contains("12.00"))
    throw new InvalidOperationException("単一帳票と差分の表示書式が一致しません。");
Console.WriteLine(changes);

#if SI_SCOPED_ROWS
[TypedSpike.GenerateTypedFields]
#endif
[GenerateInspection, GenerateFieldCatalog("run")]
public sealed partial record Run([property: FieldId("peaks")] IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, decimal Area);
public sealed record Calibration(string Id, decimal Factor);
