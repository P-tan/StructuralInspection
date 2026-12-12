using System.Collections.Immutable;
using System.Globalization;
using StructuralInspection;
using Measurement = StructuralInspection.ReportValue<double>;

// 1. カタログは一度だけ作る。カウンターは評価回数を確認するために使う。
int mappings = 0, calculations = 0;
var catalog = ReportView.CreateFieldCatalog().MapSource<ReportInput>(input =>
{
    mappings++;
    return new ReportView(input, () => calculations++);
});
FieldReference Field(string id) => new(catalog.Id, new(id));
var count = new FieldSelection(Field("count"));
var metrics = catalog.Prepare(count, new FieldSelection(Field("mean")),
    new FieldSelection(Field("sd")), new FieldSelection(Field("cv")));
Check(mappings == 0, "定義の取得時に入力を評価しました。");

// 2. 同じ測定データに異なる集計条件を渡す。左右で対象が重ならなくてもよい。
var data = new Chromatogram([new(1, 10, 2), new(2, 30), new(3, 80), new(4, 10), new(5, null), new(6, 0)]);
ReportInput Select(params int[] ids) => new(data, new ReportCondition([.. ids]));
var before = Select(1, 2);
var after = Select(3);
var comparison = metrics.CompareStructure(before, after);
Check(mappings == 0, "比較の作成時に入力を評価しました。");
Check(comparison.Changes.Count() == 4, "件数・平均・標準偏差・CV が変化するはずです。");
var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
var projection = comparison.Project();
string markdown = projection.RenderMarkdown(context);
string html = projection.RenderHtml(context);
Console.WriteLine(markdown);
Check(markdown.Contains("80") && html.Contains("80"), "両媒体に変更後の平均が必要です。");
Check(mappings == 2 && calculations == 2, "比較と両媒体の出力で左右各一度の計算を期待します。");

// 3. 個別値の取得は別の評価。同じ Read の結果は再列挙しても共有される。
var values = metrics.Read(before).Select(v => ((FieldValue.Present)v).Scalar.Value);
var firstRead = values.ToArray();
Check(firstRead.SequenceEqual(values), "再列挙で結果が変わりました。");
Check(mappings == 3 && calculations == 3, "読み取りの中で集計を共有できませんでした。");
Check(firstRead is
    [2, Measurement.Value(20), Measurement.Value(10), Measurement.Value(50)], "集計結果が不正です。");
Check(!metrics.CompareStructure(Select(1), Select(4)).HasChanges, "対象の違いだけでは集計値は変わりません。");

// 4. 行の指定と集計条件は独立。面積や件数だけなら統計計算は実行しない。
var completed = calculations;
var row = ElementSelector.ByKey(Field("peaks"), 1);
var areas = catalog.Prepare(new FieldSelection(Field("area"), row), new FieldSelection(Field("corrected"), row), count);
Check(areas.Read(after).Select(v => ((FieldValue.Present)v).Scalar.Value).ToArray() is [10d, 20d, 1],
    "元の面積、補正後面積と対象件数を確認してください。");
Check(calculations == completed, "選択していない統計量を計算しました。");

// 5. 行なし、親の null、面積の null、集計不能、測定エラーを区別する。
FieldValue Area(ReportInput input, int id) => catalog.Prepare(new FieldSelection(
    Field("area"), ElementSelector.ByKey(Field("peaks"), id))).Read(input).Single();
Check(Area(before, 99) is FieldValue.Missing, "行がありません。");
var noData = before with { Data = new(null) };
Check(Area(noData, 1) is FieldValue.NullAncestor, "ピーク一覧が null です。");
Check(metrics.Read(noData).ToArray() is [FieldValue.Present { Scalar.Value: null },
    FieldValue.Present { Scalar.Value: Measurement.Unavailable { Code: "NoData" } }, _, _], "入力がありません。");
Check(Area(before, 5) is FieldValue.Present { Scalar.Value: null }, "面積自体が null です。");
Check(metrics.Read(Select()).ToArray() is [FieldValue.Present { Scalar.Value: 0 },
    FieldValue.Present { Scalar.Value: Measurement.Unavailable { Code: "Empty" } }, _, _], "対象がありません。");
Check(metrics.Read(Select(5)).Last() is FieldValue.Present { Scalar.Value: Measurement.Error { Code: "NoArea" } },
    "面積が未入力です。");
Check(metrics.Read(Select(6)).Last() is FieldValue.Present { Scalar.Value: Measurement.Unavailable { Code: "ZeroMean" } },
    "平均がゼロなので CV を計算できません。");

static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
}

public sealed record ReportInput(Chromatogram Data, ReportCondition Condition);
public sealed record ReportCondition(ImmutableHashSet<int> PeakIds);
public sealed record Chromatogram(ImmutableList<Peak>? Peaks);
public sealed record Peak([property: InspectionKey] int Id, [property: FieldId("area")] double? Area, double Factor = 1)
{
    [FieldId("corrected")]
    public double? CorrectedArea => Area * Factor;
}

[GenerateFieldCatalog("analysis")]
public sealed partial class ReportView
{
    private readonly Lazy<Peak[]?> selected;
    private readonly Lazy<Summary> summary;

    public ReportView(ReportInput input, Action onCalculate)
    {
        Peaks = input.Data.Peaks;
        selected = new(() => Peaks?.Where(p => input.Condition.PeakIds.Contains(p.Id)).ToArray());
        summary = new(() =>
        {
            onCalculate();
            return Summary.Calculate(selected.Value);
        });
    }

    [FieldId("peaks")] public IReadOnlyList<Peak>? Peaks { get; }
    [FieldId("count")] public int? Count => selected.Value?.Length;
    [FieldId("mean")] public Measurement Mean => summary.Value.Mean;
    [FieldId("sd")] public Measurement StandardDeviation => summary.Value.StandardDeviation;
    [FieldId("cv")] public Measurement CV => summary.Value.CV;
}

// 分析方法はアプリが決める。ここでは元の面積の母標準偏差と百分率の CV を使う。
internal sealed record Summary(Measurement Mean, Measurement StandardDeviation, Measurement CV)
{
    public static Summary Calculate(Peak[]? peaks)
    {
        static Summary Invalid(Measurement reason) => new(reason, reason, reason);
        if (peaks is null) return Invalid(new Measurement.Unavailable("NoData"));
        if (peaks.Length == 0) return Invalid(new Measurement.Unavailable("Empty"));
        if (peaks.Any(p => p.Area is null)) return Invalid(new Measurement.Error("NoArea"));
        var areas = peaks.Select(p => p.Area!.Value).ToArray();
        double mean = areas.Average();
        double sd = Math.Sqrt(areas.Average(a => (a - mean) * (a - mean)));
        return new(new Measurement.Value(mean), new Measurement.Value(sd),
            mean == 0 ? new Measurement.Unavailable("ZeroMean") : new Measurement.Value(100 * sd / mean));
    }
}
