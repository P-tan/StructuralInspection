using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only model: two repeated scopes, with different key domains.
public sealed record RepeatProbeSource(
    IReadOnlyDictionary<string, RepeatProbeSample> Samples);
public sealed record RepeatProbeSample(IReadOnlyList<RepeatProbePeak> Peaks);
public sealed record RepeatProbePeak(int Id, double? Area);

public sealed class RepeatProbeQualityView(RepeatProbePeak source)
{
    [InspectionKey]
    public int Id => source.Id;
    public double? Score => source.Area * 2;
}

[GenerateInspection]
public sealed record RepeatProbeLogicalRoot(
    IReadOnlyDictionary<string, RepeatProbeLogicalSample> Samples);
public sealed record RepeatProbeLogicalSample(
    IReadOnlyList<RepeatProbeQualityView> Peaks);

public sealed class V4NestedRepeatProbeTests
{
    private const string SampleScope = "samples";
    private const string PeakScope = "peaks";
    private const string ScoreField = "peak-quality:score";

    private sealed record SavedBinding(string Scope, string Kind, string? Payload);
    private sealed record SavedSelection(string Field, IReadOnlyList<SavedBinding> Bindings);

    private abstract record ValueResult
    {
        internal sealed record Present(int Key, double? Value) : ValueResult;
        internal sealed record Missing(string Scope) : ValueResult;
    }

    // Prepared selection for this fixture only. Production APIs are not proposed
    // by these private records. All is supported at the inner scope.
    private sealed record PreparedSelection(string SampleKey, int? PeakKey)
    {
        internal IReadOnlyList<ValueResult> Evaluate(
            RepeatProbeSource source, Func<RepeatProbePeak, RepeatProbeQualityView> map)
        {
            if (!source.Samples.TryGetValue(SampleKey, out var sample))
                return [new ValueResult.Missing(SampleScope)];

            // Validate key uniqueness in this visited scope before evaluating
            // any values. A successful selection does not prove the validity
            // of other, unvisited scopes.
            var index = new Dictionary<int, RepeatProbePeak>();
            foreach (var peak in sample.Peaks)
                if (!index.TryAdd(peak.Id, peak))
                    throw new ArgumentException("Duplicate peak key.");

            if (PeakKey is int key)
                return index.TryGetValue(key, out var peak)
                    ? [new ValueResult.Present(key, map(peak).Score)]
                    : [new ValueResult.Missing(PeakScope)];

            // Preserve source order for All (do not depend on map enumeration).
            return sample.Peaks.Select(peak =>
                (ValueResult)new ValueResult.Present(peak.Id, map(peak).Score)).ToArray();
        }
    }

    private static PreparedSelection? Prepare(
        SavedSelection selection, Func<string, int> decodePeak)
    {
        if (selection.Field != ScoreField || selection.Bindings.Count != 2)
            return null;
        var outer = selection.Bindings[0];
        var inner = selection.Bindings[1];
        if (outer.Scope != SampleScope || outer.Kind != "byKey" ||
            outer.Payload is not string sampleKey || inner.Scope != PeakScope)
            return null;
        if (inner.Kind == "all" && inner.Payload is null)
            return new(sampleKey, null);
        if (inner.Kind != "byKey" || inner.Payload is not string peakKey)
            return null;
        return new(sampleKey, decodePeak(peakKey));
    }

    private static RepeatProbeSource CreateSource(params RepeatProbePeak[] peaks)
        => new(new Dictionary<string, RepeatProbeSample>(StringComparer.OrdinalIgnoreCase)
        {
            ["SAMPLE-A"] = new(peaks),
            ["SAMPLE-B"] = new([new(102, 1000)])
        });

    [Fact]
    public void Nested_prepared_key_selection_preserves_comparer_and_only_maps_selected_element()
    {
        int decodes = 0;
        int maps = 0;
        int Decode(string payload)
        {
            decodes++;
            return int.Parse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }
        RepeatProbeQualityView Map(RepeatProbePeak peak)
        {
            maps++;
            return new(peak);
        }
        var saved = new SavedSelection(ScoreField,
            [new(SampleScope, "byKey", "sample-a"), new(PeakScope, "byKey", "102")]);
        var plan = Assert.IsType<PreparedSelection>(Prepare(saved, Decode));
        Assert.Equal(1, decodes);
        Assert.Equal(0, maps);

        var before = CreateSource(new(101, 5), new(102, 10));
        var after = CreateSource(new(102, 20), new(101, 5));
        Assert.Equal(new ValueResult.Present(102, 20),
            Assert.Single(plan.Evaluate(before, Map)));
        Assert.Equal(new ValueResult.Present(102, 40),
            Assert.Single(plan.Evaluate(after, Map)));
        Assert.Equal(1, decodes);
        Assert.Equal(2, maps);
    }

    [Fact]
    public void Null_missing_and_empty_repeat_are_distinct()
    {
        var plan = new PreparedSelection("sample-a", 102);
        var all = new PreparedSelection("sample-a", null);
        static RepeatProbeQualityView Map(RepeatProbePeak peak) => new(peak);
        Assert.Equal(new ValueResult.Present(102, null),
            Assert.Single(plan.Evaluate(CreateSource(new RepeatProbePeak(102, null)), Map)));
        Assert.Equal(new ValueResult.Missing(PeakScope),
            Assert.Single(plan.Evaluate(CreateSource(), Map)));
        Assert.Empty(all.Evaluate(CreateSource(), Map));
        var emptyRoot = new RepeatProbeSource(new Dictionary<string, RepeatProbeSample>());
        Assert.Equal(new ValueResult.Missing(SampleScope),
            Assert.Single(plan.Evaluate(emptyRoot, Map)));
        Assert.Equal(new ValueResult.Missing(SampleScope),
            Assert.Single(all.Evaluate(emptyRoot, Map)));
        Assert.Equal(new ValueResult.Present(102, 4),
            all.Evaluate(CreateSource(new(102, 2), new(101, 1)), Map)[0]);
    }

    [Fact]
    public void Bad_scope_order_or_count_is_rejected_before_decoding()
    {
        static int Decode(string _) => throw new InvalidOperationException("Must not decode.");
        Assert.Null(Prepare(new(ScoreField, [new(SampleScope, "byKey", "A")]), Decode));
        Assert.Null(Prepare(new(ScoreField,
            [new(PeakScope, "byKey", "102"), new(SampleScope, "byKey", "A")]), Decode));
        Assert.Null(Prepare(new(ScoreField,
            [new(SampleScope, "byKey", "A"), new(PeakScope, "byIndex", "0")]), Decode));
    }

    [Fact]
    public void Duplicate_key_in_visited_scope_rejected_before_mapping()
    {
        var plan = new PreparedSelection("sample-a", 102);
        var data = CreateSource(new(101, 1), new(101, 2), new(102, 3));
        Assert.Throws<ArgumentException>(()=>plan.Evaluate(data,
            _=>throw new InvalidOperationException("Must not map.")));
    }

    [Fact]
    public void Existing_comparison_aligns_nested_logical_extension_values()
    {
        // Explicit eager view assembly is intentionally limited to this fixture.
        // It proves comparison semantics, not general catalog composition or laziness.
        static RepeatProbeLogicalRoot View(string key, params RepeatProbePeak[] peaks)
            => new(new Dictionary<string, RepeatProbeLogicalSample>(StringComparer.OrdinalIgnoreCase)
            {
                [key] = new(peaks.Select(p=>new RepeatProbeQualityView(p)).ToArray())
            });

        var before = View("SAMPLE-A", new(101, 5), new(102, 10));
        var after = View("sample-a", new(102, 20), new(101, 5), new(103, 30));
        var changes = before.Diff(after).ToArray();
        Assert.Equal(3, changes.Length);
        Assert.Single(changes, c=>c is Change.Added);
        Assert.Single(changes, c=>c is Change.Reordered);
        var modified = Assert.IsType<Change.Modified>(
            Assert.Single(changes, c=>c is Change.Modified));
        Assert.Equal(nameof(RepeatProbeQualityView.Score),
            Assert.IsType<PathSegment.Member>(modified.Path.LastSegment).Id);
        var keys = modified.Path.OfType<PathSegment.Key>().ToArray();
        Assert.Equal(2, keys.Length);
        Assert.True(StringComparer.OrdinalIgnoreCase.Equals("sample-a",
            Assert.IsType<string>(keys[0].Value)));
        Assert.Equal(102, Assert.IsType<int>(keys[1].Value));
        Assert.Equal(changes, ReflectionInspection.Diff(before, after).ToArray());
        Assert.Equal(changes, before.Inspect().Diff(after.Inspect()).ToArray());
    }
}
