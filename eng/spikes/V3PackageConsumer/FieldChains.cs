using StructuralInspection;

[GenerateFieldCatalog("chromatogram", TypedFields = true)]
public sealed partial record Chromatogram(Instrument Pump, Instrument Detector, IReadOnlyList<Run> Runs);
public sealed record Instrument(string Name);
public sealed record Run([property: InspectionKey] int Id, IReadOnlyList<Measurement> Samples);
public sealed record Measurement(decimal Area);

internal static class FieldChains
{
    internal static void Verify(FieldCatalog<Chromatogram> catalog)
    {
        var runs = Chromatogram.Fields.Runs;
        FieldSelection area = runs.ByKey(7).Samples.ByIndex(0).Area;
        var before = new Chromatogram(new("P"), new("D"), [new(9, [new(99)]), new(7, [new(10), new(15)])]);
        var after = before with { Runs = [new(7, [new(12), new(25)]), new(9, [new(100)])] };
        var selected = catalog.Prepare(Chromatogram.Fields.Pump.Name, Chromatogram.Fields.Detector.Name, area);
        if (selected.Read(before).ToArray() is not [FieldValue.Present { Scalar.Value: "P" },
            FieldValue.Present { Scalar.Value: "D" }, FieldValue.Present { Scalar.Value: 10m }])
            throw new InvalidOperationException("Grouped or nested field identity was lost.");

        var saved = selected.Export();
        if (saved.Version != 1 || saved.Selections[2].ElementSelectors is not
            [SavedElementSelector { Kind: SavedRepeatKind.ByKey, Key.Payload: "7" },
             SavedElementSelector { Kind: SavedRepeatKind.ByIndex, Index: 0 }])
            throw new InvalidOperationException("Nested selectors did not preserve their order.");
        var changes = catalog.Restore(saved).CompareStructure(before, after).Changes;
        if (changes.Single() is not Change.Modified
            { Before: InspectionNode.Scalar { Value: 10m }, After: InspectionNode.Scalar { Value: 12m } })
            throw new InvalidOperationException("Expected only the first measurement of run 7 to change.");

        var all = catalog.Prepare(runs.All().Samples.All().Area);
        if (all.Read(before).ToArray() is not [FieldValue.Present { Scalar.Value: 99m },
            FieldValue.Present { Scalar.Value: 10m }, FieldValue.Present { Scalar.Value: 15m }])
            throw new InvalidOperationException("Explicit All should visit every measurement in input order.");
    }
}
