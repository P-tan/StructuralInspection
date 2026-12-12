using Reading = StructuralInspection.ReportValue<decimal?>;
using System.Globalization;
using StructuralInspection;

// 標準の帳票値を使うと、カタログが基本型と状態を区別する。
var catalog = Run.CreateFieldCatalog();
var rows = new FieldReference(catalog.Id, new("rows"));
var area = new FieldReference(catalog.Id, new("area"));
// データを開く前に小数点以下の桁数を設定できる列を提示する。
if (!catalog.TryGetField(area, out var field) || !field.IsNumeric || field.BasicType != typeof(decimal?))
    throw new InvalidOperationException("面積に数値書式を指定できません。");
var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
string format = "F2";
var display = catalog.CreatePresentation(FieldFormat.Variant<Reading?, decimal?>(area,
    (number, c) => number?.ToString(format, c.Culture) ?? "未入力",
    (reading, c) => reading switch
    {
        Reading.Text text => text.Data,
        Reading.Unavailable { Code: "N/A" } => c.UICulture.TwoLetterISOLanguageName == "ja" ? "測定不能" : "N/A",
        Reading.Unavailable state => state.Code,
        Reading.Error error => error.Code,
        null => "未登録",
        _ => throw new InvalidOperationException()
    }));

var before = new Run([new(1, new Reading.Unavailable("N/A")), new(2, new Reading.Value(1.234m))]);
var after = new Run([new(1, new Reading.Value(4.567m)), new(2, new Reading.Text("1.23"))]);
var report = catalog.Prepare(new FieldSelection(area, RepeatBinding.All(rows)));
foreach (var value in report.Read(after).OfType<FieldValue.Present>())
    Console.WriteLine(value.GetDisplayValue(context, display));

// 表示が同じ「1.23」でも、数値から文字列への変更を検出する。
if (report.Compare(before, after).Changes.Count() != 2)
    throw new InvalidOperationException("元の値の変更が失われました。");

// 測定不能から回復した行を、画面の表示文字列で検索して出力する。
var filter = RepeatBinding.WhereDisplayValue(rows, area, context, text => text.Contains("測定不能"), display);
var changes = catalog.Prepare(new FieldSelection(area, filter)).Compare(before, after);
var render = new RenderConfiguration { Presentation = display };
var view = changes.Project();
string markdown = view.RenderMarkdown(context, render);
string html = view.RenderHtml(context, render);
Console.WriteLine(markdown);
if (changes.Changes.Count() != 1 || !markdown.Contains("測定不能") || !markdown.Contains("4.57") ||
    !html.Contains("4.57") || html.Contains("1.23"))
    throw new InvalidOperationException("測定不能から数値に変わった行を期待しています。");

[GenerateFieldCatalog("run")]
public sealed partial record Run([property: FieldId("rows")] IReadOnlyList<Row> Rows);
public sealed record Row([property: InspectionKey] int Id, [property: FieldId("area")] Reading? Area);
