using StructuralInspection;
using Xunit;

namespace CatalogConsumer.Tests;

[GenerateFieldCatalog("instrument")]
public sealed partial record Batch([property: FieldId("channels")] IReadOnlyList<Channel> Channels);

public sealed record Channel(string Code, int Slot, [property: FieldId("flow")] Reading Flow);

[InspectionAtomic]
public sealed record Reading(decimal? Rate, string? Status);

public sealed class CatalogConsumerCompatibilityTests
{
    // Released application data. Never regenerate these from the candidate catalog in CI.
    private static readonly FieldReference Channels = new(new("instrument"), new("channels"));
    private static readonly FieldReference Flow = new(new("instrument"), new("flow"));
    private static readonly FieldSelectionSnapshot AllChannels = new(1,
        [new(Flow, [new(Channels, SavedRepeatKind.All)])]);
    private static readonly FieldSelectionSnapshot ChannelA = new(1,
        [new(Flow, [new(Channels, SavedRepeatKind.ByKey, Key: new("string", 1, "A"))])]);

    private sealed record Shape(Type? Storage, Type? Basic, GroupKind Kind, Type? Key);
    private static readonly Shape Released = new(typeof(Reading), typeof(decimal?), GroupKind.KeyedSequence, typeof(string));

    private static Shape Describe(FieldCatalog<Batch> catalog)
    {
        Assert.True(catalog.TryGetField(Flow, out var field));
        Assert.True(catalog.TryGetField(Channels, out var scope));
        var repeat = Assert.IsType<FieldRepetition>(scope.Repetition);
        return new(field.ValueType, field.BasicType, repeat.Kind, repeat.KeyType);
    }

    private static FieldCatalog<Batch> Create(bool reflection, InspectionConfiguration? options = null)
        => reflection ? ReflectionInspection.CreateFieldCatalog<Batch>(new("instrument"), options)
                      : Batch.CreateFieldCatalog(options);

    private static FieldCatalog<Batch> WithRate(FieldCatalog<Batch> catalog)
        => catalog.WithVariant<Reading, decimal?>(Flow, reading => (reading.Status is null, reading.Rate));

    private static FieldCatalog<Batch> ByCode(bool reflection, StringComparer comparer, string policy)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<Channel>().Key(row => row.Code, comparer, policy);
        return WithRate(Create(reflection, builder.Build()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Released_report_checks_structure_key_and_value_on_real_inputs(bool reflection)
    {
        var catalog = ByCode(reflection, StringComparer.Ordinal, "code-ordinal-v1");
        Assert.Equal(Released, Describe(catalog));
        var report = catalog.Restore(ChannelA);
        var input = new Batch([new("B", 1, new(null, "ND")), new("A", 2, new(1.25m, null))]);
        var value = Assert.IsType<FieldValue.Present>(Assert.Single(report.Read(input)));
        Assert.Equal(new Reading(1.25m, null), value.Scalar.Value);
        Assert.IsType<Change.Modified>(Assert.Single(report.CompareStructure(input, new([new("A", 2, new(null, "ND"))])).Changes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Restoring_all_does_not_validate_key_type_or_alignment_kind(bool reflection)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<Channel>().Key(row => row.Slot);
        var bySlot = WithRate(Create(reflection, builder.Build()));
        var byPosition = WithRate(Create(reflection));

        bySlot.Restore(AllChannels);
        byPosition.Restore(AllChannels);
        Assert.Equal(Released with { Key = typeof(int) }, Describe(bySlot));
        Assert.Equal(Released with { Kind = GroupKind.Sequence, Key = null }, Describe(byPosition));
        Assert.Throws<FieldSelectionRestoreException>(() => bySlot.Restore(ChannelA));
        Assert.Throws<FieldSelectionRestoreException>(() => byPosition.Restore(ChannelA));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Restoring_a_key_does_not_check_the_basic_type_of_its_value(bool reflection)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<Channel>().Key(row => row.Code, StringComparer.Ordinal, "code-ordinal-v1");
        var changed = Create(reflection, builder.Build()).WithVariant<Reading, double?>(Flow,
            reading => (reading.Status is null, (double?)reading.Rate));

        changed.Restore(ChannelA);
        Assert.Equal(Released with { Basic = typeof(double?) }, Describe(changed));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_same_schema_and_key_token_can_have_different_lookup_semantics(bool reflection)
    {
        var ordinal = ByCode(reflection, StringComparer.Ordinal, "code-ordinal-v1");
        var folded = ByCode(reflection, StringComparer.OrdinalIgnoreCase, "code-folded-v1");
        Assert.Equal(Released, Describe(ordinal));
        Assert.Equal(Released, Describe(folded));

        var input = new Batch([new("a", 1, new(1.25m, null))]);
        Assert.IsType<FieldValue.Missing>(Assert.Single(ordinal.Restore(ChannelA).Read(input)));
        Assert.IsType<FieldValue.Present>(Assert.Single(folded.Restore(ChannelA).Read(input)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Value_equality_needs_its_own_probe_even_when_shape_and_lookup_are_unchanged(bool reflection)
    {
        var exact = ByCode(reflection, StringComparer.Ordinal, "code-ordinal-v1");
        static decimal? Round(decimal? n) => n.HasValue ? decimal.Round(n.Value, 1) : null;
        var tenths = EqualityComparer<decimal?>.Create(
            (x, y) => Round(x) == Round(y), x => Round(x).GetHashCode());
        var rounded = exact.WithVariantComparer(Flow, tenths, EqualityComparer<Reading>.Default);
        Assert.Equal(Released, Describe(rounded));

        var before = new Batch([new("A", 1, new(1.21m, null))]);
        var after = new Batch([new("A", 1, new(1.22m, null))]);
        Assert.True(exact.Restore(ChannelA).CompareStructure(before, after).HasChanges);
        Assert.False(rounded.Restore(ChannelA).CompareStructure(before, after).HasChanges);
    }
}
