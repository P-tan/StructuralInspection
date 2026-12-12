using StructuralInspection;

var before = new Sample(100m, 1m);
var after = new Sample(50m, 2m);

// 1. 元の値を監査する。面積と係数は両方とも変わった。
var sourceTree = after.Inspect();
var audit = before.CompareStructure(after);
if (sourceTree is not InspectionNode.Group || audit.Changes.Count() != 2)
    throw new InvalidOperationException("入力の変更は2件です。");

// 2. 必要な結果から View を定義する。補正後面積はどちらも 100。
var previous = new ResultView(before);
var current = new ResultView(after);
Console.WriteLine(current.Inspect().RenderMarkdown(PresentationContext.Current));
if (previous.CompareStructure(current).HasChanges)
    throw new InvalidOperationException("補正後面積は同じです。");

// 3. 利用者が項目を選ぶ場合は View を元の入力型につなぐ。
var results = ResultView.CreateFieldCatalog();
var corrected = new FieldSelection(new(results.Id, new("corrected")));
var selected = results.MapSource<Sample>(sample => new ResultView(sample)).Prepare(corrected);
if (selected.Read(after).Single() is not FieldValue.Present { Scalar.Value: 100m } ||
    selected.CompareStructure(before, after).HasChanges)
    throw new InvalidOperationException("選択した計算結果は同じです。");

// 4. 元の項目と計算項目を一緒に選ぶ。面積だけが変わり、係数は比較対象外。
var samples = Sample.CreateFieldCatalog();
var area = new FieldSelection(new(samples.Id, new("area")));
var combined = samples.Extend(results, sample => new ResultView(sample)).Prepare(area, corrected);
var comparison = combined.CompareStructure(before, after);
if (comparison.Changes.Single() is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 100m }, After: InspectionNode.Scalar { Value: 50m } })
    throw new InvalidOperationException("選択した入力の変更は面積のみです。");
Console.WriteLine(comparison.Project().RenderMarkdown(PresentationContext.Current));

[GenerateInspection, GenerateFieldCatalog("sample")]
public sealed partial record Sample([property: FieldId("area")] decimal Area, decimal Factor);

[GenerateInspection, GenerateFieldCatalog("result")]
public sealed partial class ResultView(Sample sample)
{
    [FieldId("corrected")]
    public decimal CorrectedArea => sample.Area * sample.Factor;
}
