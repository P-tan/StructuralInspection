using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only feasibility spike. Not the proposed public catalog contract.
[GenerateInspection]
public sealed class CatalogSpikeView(CatalogSpikeSource source)
{
    public double FlowRate => source.FlowRate;
    public double TotalVolume => source.FlowRate * source.Duration;
}

public sealed record CatalogSpikeSource(
    double FlowRate, double Duration,
    IReadOnlyDictionary<string, CatalogSpikePeak> Peaks);

public sealed class CatalogSpikePeak(double area)
{
    public int ReadCount { get; private set; }
    public double Area
    {
        get
        {
            ReadCount++;
            return area;
        }
    }
}

public sealed class V4CatalogFeasibilityTests
{
    // Simulate persisted IDs and a single keyed repeat scope.
    private sealed record SavedSelection(string Field, string Scope, string Key);
    private sealed record PreparedSelection(Func<CatalogSpikeSource, double?> Read);
    private const string AreaField = "auto:m:Peaks/e/m:Area";
    private const string PeakScope = "auto:m:Peaks";

    // Hand-authored schema fixture: no data instance or getter required.
    // This is NOT proof of source-generated catalog discovery or general codecs.
    private static PreparedSelection? Prepare(
        SavedSelection selection, Func<string, string> decode)
    {
        if (selection.Field != AreaField || selection.Scope != PeakScope)
            return null;
        var key = decode(selection.Key);
        return new(source => source.Peaks.TryGetValue(key, out var peak)
            ? peak.Area : null);
    }

    [Fact]
    public void Existing_generated_comparison_supports_logical_view_and_calculated_values()
    {
        var before = new CatalogSpikeView(new CatalogSpikeSource(
            1, 60, new Dictionary<string, CatalogSpikePeak>()));
        var after = new CatalogSpikeView(new CatalogSpikeSource(
            2, 30, new Dictionary<string, CatalogSpikePeak>()));

        // Only FlowRate changes; TotalVolume is unchanged.
        var change = Assert.IsType<Change.Modified>(Assert.Single(before.Diff(after)));
        var member = Assert.IsType<PathSegment.Member>(change.Path.LastSegment);
        Assert.Equal(nameof(CatalogSpikeView.FlowRate), member.Id);
        Assert.Equal(before.Inspect(), ReflectionInspection.Inspect(before));
        Assert.Equal(after.Inspect(), ReflectionInspection.Inspect(after));
    }

    [Fact]
    public void Saved_selection_prepares_once_and_preserves_actual_key_comparer()
    {
        int decodes = 0;
        string Decode(string value)
        {
            decodes++;
            return value;
        }
        var selected = new CatalogSpikePeak(10);
        var unselected = new CatalogSpikePeak(99);
        var data = new CatalogSpikeSource(1, 60,
            new Dictionary<string, CatalogSpikePeak>(StringComparer.OrdinalIgnoreCase)
            {
                ["PEAK-A"] = selected,
                ["PEAK-B"] = unselected
            });

        var plan = Assert.IsType<PreparedSelection>(
            Prepare(new(AreaField, PeakScope, "peak-a"), Decode));
        Assert.Equal(1, decodes);
        Assert.Equal(0, selected.ReadCount);
        Assert.Equal(0, unselected.ReadCount);
        Assert.Equal(10d, plan.Read(data));
        Assert.Equal(10d, plan.Read(data));
        Assert.Equal(1, decodes);
        Assert.Equal(2, selected.ReadCount);
        Assert.Equal(0, unselected.ReadCount);

        // A missing runtime key is not an unknown catalog field.
        var missing = data with { Peaks = new Dictionary<string, CatalogSpikePeak>() };
        Assert.Null(plan.Read(missing));
    }

    [Fact]
    public void Invalid_saved_scope_or_field_is_rejected_before_decode_or_value_access()
    {
        int decodes = 0;
        string Decode(string value) { decodes++; return value; }

        Assert.Null(Prepare(new("unknown", PeakScope, "A"), Decode));
        Assert.Null(Prepare(new(AreaField, "wrong-scope", "A"), Decode));
        Assert.Equal(0, decodes);
    }

    [Fact]
    public void Typed_key_codec_round_trips_without_current_culture()
    {
        // Minimal explicit application-owned codec, not a library API.
        var key = new CatalogSpikePeakId(102);
        var payload = key.Value.ToString(CultureInfo.InvariantCulture);
        var decoded = new CatalogSpikePeakId(int.Parse(payload,
            NumberStyles.Integer, CultureInfo.InvariantCulture));
        Assert.Equal(key, decoded);
        Assert.Equal("102", payload);
    }

    private readonly record struct CatalogSpikePeakId(int Value);
}
