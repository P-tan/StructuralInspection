using Xunit;

namespace StructuralInspection.Tests;

[InspectionAtomic]
public readonly record struct AtomicAmount(int Cents);

[GenerateInspection, GenerateFieldCatalog("invoice", TypedFields = true)]
public sealed partial record NullableInvoice(AtomicAmount? Price);

public sealed class NullableAtomicCatalogTests
{
    private static IEqualityComparer<AtomicAmount> WholeUnits()
        => EqualityComparer<AtomicAmount>.Create(
            (x, y) => x.Cents / 100 == y.Cents / 100, x => x.Cents / 100);

    private static InspectionConfiguration Options(IEqualityComparer<AtomicAmount> comparer, string? id = null)
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<AtomicAmount>().Equality(comparer, id);
        return builder.Build();
    }

    private static FieldCatalog<NullableInvoice> Catalog(bool reflection, InspectionConfiguration? options = null)
        => reflection ? ReflectionInspection.CreateFieldCatalog<NullableInvoice>(new("invoice"), options)
            : NullableInvoice.CreateFieldCatalog(options);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nullable_atomic_field_has_one_declared_type_and_formatter_for_present_and_null_values(bool reflection)
    {
        var catalog = Catalog(reflection);
        var price = NullableInvoice.Fields.Price;
        Assert.True(catalog.TryGetField(price.Reference, out var definition));
        Assert.Equal(typeof(AtomicAmount?), definition.ValueType);
        var display = catalog.CreatePresentation(price.Format((amount, _) =>
            amount is { } value ? $"{value.Cents} cents" : "absent"));
        var selection = catalog.Prepare(price);
        foreach (var input in new[] { new NullableInvoice(null), new NullableInvoice(new AtomicAmount(101)) })
        {
            var present = Assert.IsType<FieldValue.Present>(Assert.Single(selection.Read(input)));
            Assert.Equal(definition.ValueType, present.Scalar.DeclaredType);
            Assert.Equal(input.Price, present.Scalar.Value);
            Assert.Equal(input.Price is null ? "absent" : "101 cents",
                present.GetDisplayValue(PresentationContext.Current, display));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nullable_field_comparison_overrides_underlying_policy_only_for_the_selected_field(bool reflection)
    {
        var catalog = Catalog(reflection, Options(WholeUnits(), "whole"));
        var price = NullableInvoice.Fields.Price;
        var left = new NullableInvoice(new AtomicAmount(101));
        var right = new NullableInvoice(new AtomicAmount(102));
        Assert.False(catalog.Prepare(price).CompareStructure(left, right).HasChanges);
        var exact = price.WithComparer(catalog, EqualityComparer<AtomicAmount?>.Default).Prepare(price);
        var change = Assert.IsType<Change.Modified>(Assert.Single(exact.CompareStructure(left, right).Changes));
        Assert.Equal(left.Price, Assert.IsType<InspectionNode.Scalar>(change.Before).Value);
        Assert.Equal(right.Price, Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        Assert.True(exact.CompareStructure(left, new(null)).HasChanges);
        Assert.False(exact.CompareStructure(new(null), new(null)).HasChanges);
    }

    [Fact]
    public void Lifted_comparer_preserves_policy_identity_and_hash_across_backends()
    {
        var comparer = WholeUnits();
        var input = new NullableInvoice(new AtomicAmount(101));
        var peer = new NullableInvoice(new AtomicAmount(102));
        var generated = input.Inspect(Options(comparer));
        var reflected = ReflectionInspection.Inspect(peer, Options(comparer));
        Assert.Equal(generated, reflected);
        Assert.Equal(generated.GetHashCode(), reflected.GetHashCode());
        Assert.False(generated.CompareStructure(reflected).HasChanges);
        Assert.True(generated.CompareStructure(ReflectionInspection.Inspect(input, Options(WholeUnits()))).HasChanges);

        var named = input.Inspect(Options(comparer, "whole"));
        var other = ReflectionInspection.Inspect(peer, Options(WholeUnits(), "whole"));
        Assert.Equal(named, other);
        Assert.Equal(named.GetHashCode(), other.GetHashCode());
        Assert.True(named.CompareStructure(ReflectionInspection.Inspect(input, Options(comparer, "other"))).HasChanges);
    }

    [Fact]
    public void Atomic_value_and_nullable_value_are_distinct_declared_domains()
    {
        var amount = new AtomicAmount(101);
        var required = ReflectionInspection.Inspect(amount);
        var optional = ReflectionInspection.Inspect<AtomicAmount?>(amount);
        Assert.NotEqual(required, optional);
        Assert.IsType<Change.Modified>(Assert.Single(required.CompareStructure(optional).Changes));
        Assert.False(optional.CompareStructure(ReflectionInspection.Inspect<AtomicAmount?>(amount)).HasChanges);
    }
}
