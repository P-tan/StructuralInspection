using StructuralInspection;

var runs = Run.CreateFieldCatalog();
var peaks = Run.Fields.Peaks;
var correction = Correction.CreateFieldCatalog();
var summary = Summary.CreateFieldCatalog();
var combined = runs
    .Extend(summary, run => new Summary(run.Peaks.Count))
    .ExtendElement(peaks.Reference, correction, (Peak peak) => new Correction(peak.Area * 2));

var selected = combined.Prepare(Summary.Fields.Count,
    new FieldSelection(Correction.Fields.Result.Reference, ElementSelector.ByKey(peaks.Reference, 1)));
var saved = selected.Export();
var restored = combined.Restore(saved);
var before = new Run([new(1, 4)]);
var after = new Run([new(2, 5), new(1, 9)]);
if (!restored.Read(after).Cast<FieldValue.Present>().Select(x => x.Scalar.Value)
        .SequenceEqual(new object[] { 2, 18 }) ||
    restored.CompareStructure(before, after).Changes.Count() != 2)
    throw new InvalidOperationException("合成の失敗");

try
{
    runs.ExtendElement(peaks.Reference, correction, (Run run) => new Correction(run.Peaks.Count));
    throw new InvalidOperationException("要素型が一致しない");
}
catch (ArgumentException e) when (e.ParamName == "scope") { }
Console.WriteLine("combined selection OK");
#if INVALID
runs.ExtendElement(peaks.Reference, correction, peak => new Correction(peak.Area * 2));
runs.ExtendElement(peaks.Reference, correction, (Peak peak) => new Summary(peak.Area));
runs.Extend(summary, (Peak peak) => new Summary(peak.Area));
#endif

[GenerateFieldCatalog("run", TypedFields = true)]
public sealed partial record Run(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, int Area);
[GenerateFieldCatalog("correction", TypedFields = true)]
public sealed partial record Correction(int Result);
[GenerateFieldCatalog("summary", TypedFields = true)]
public sealed partial record Summary(int Count);
