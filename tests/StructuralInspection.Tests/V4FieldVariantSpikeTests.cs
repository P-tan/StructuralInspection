using System.Globalization;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

// #193 feasibility only: application-owned atomic union, no production API change.
[InspectionAtomic]
public abstract record VariantProbeValue<T>
{
    private VariantProbeValue() { }
    public sealed record Value(T Data) : VariantProbeValue<T>;
    public sealed record Text(string Data) : VariantProbeValue<T>;
    public sealed record Unavailable(string Code) : VariantProbeValue<T>;
    public sealed record Error(string Code, string? Detail) : VariantProbeValue<T>;
}

[GenerateInspection]
public sealed class VariantProbeRoot(VariantProbeValue<double>? result)
{
    internal int Reads;
    public VariantProbeValue<double>? Result { get { Reads++; return result; } }
    public double Ordinary => throw new InvalidOperationException("Unselected getter.");
}

public sealed class V4FieldVariantSpikeTests
{
    private static CatalogPlan<VariantProbeRoot> Catalog(bool reflection, InspectionOptions? options = null)
    {
        if (reflection) return ReflectionInspection.CreateCatalogPlan<VariantProbeRoot>(options);
        var storage = typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas", BindingFlags.NonPublic)!;
        var descriptor = Assert.Single(storage.GetFields(BindingFlags.Static | BindingFlags.NonPublic),
            f => f.FieldType == typeof(GeneratedSchema<VariantProbeRoot>));
        return Assert.IsType<GeneratedSchema<VariantProbeRoot>>(descriptor.GetValue(null)).CreateCatalogPlan(options);
    }

    // Adapter remains entirely typed; only the Value case reaches the numeric callback.
    private static string Format(VariantProbeValue<double>? value, CultureInfo culture,
        Func<double, CultureInfo, string> numeric) => value switch
    {
        VariantProbeValue<double>.Value v => numeric(v.Data, culture),
        VariantProbeValue<double>.Text t => t.Data,
        VariantProbeValue<double>.Unavailable u => u.Code,
        VariantProbeValue<double>.Error e => e.Detail ?? e.Code,
        null => "(null)",
        _ => throw new InvalidOperationException()
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Existing_atomic_scalar_and_presentation_support_variant_transitions(bool reflection)
    {
        var catalog = Catalog(reflection);
        var field = Assert.Single(catalog.Fields, f => f.Id == "auto:m:Result");
        Assert.Equal(typeof(VariantProbeValue<double>), field.Type);
        Assert.Equal(typeof(double), field.Type.GetGenericArguments().Single());
        Assert.Contains(catalog.Fields, f => f.Id == "auto:m:Ordinary" && f.Type == typeof(double));
        var selection = catalog.Prepare(field.Id);
        VariantProbeValue<double>?[] values =
        [
            new VariantProbeValue<double>.Value(1.231),
            new VariantProbeValue<double>.Value(1.232),
            new VariantProbeValue<double>.Text("1.23"),
            new VariantProbeValue<double>.Unavailable("1.23"),
            new VariantProbeValue<double>.Error("Failure", "1.23"),
            null
        ];
        var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        int numericCalls = 0;
        var presentation = PresentationOptions.CreateBuilder();
        presentation.For<VariantProbeValue<double>?>().Formatter((v,c) =>
            Format(v,c,(n,fmt) => { numericCalls++; return n.ToString("F2",fmt); }));
        var rules = presentation.Build().Rules;

        // Exhaustive small cross-product; distinct variants with identical text
        // are still distinct comparisons. Repeated selection shares source nodes.
        foreach (var before in values)
        foreach (var after in values)
        {
            var a = new VariantProbeRoot(before);
            var b = new VariantProbeRoot(after);
            var left = catalog.Open(a);
            var right = catalog.Open(b);
            var comparison = catalog.CompareSelected(left,right,[selection]);
            Assert.Equal(0,a.Reads+b.Reads);
            Assert.Equal(!Equals(before,after),comparison.HasChanges);
            var l = Assert.Single(selection.Read(left));
            var r = Assert.Single(selection.Read(right));
            Assert.Equal(CatalogPlan<VariantProbeRoot>.Status.Present,r.Status);
            Assert.Equal(after,Assert.IsType<InspectionNode.Scalar>(r.Node).Value);
            if (comparison.HasChanges)
            {
                var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
                Assert.Same(l.Node,change.Before);
                Assert.Same(r.Node,change.After);
                var row = Assert.Single(comparison.Project(changesOnly:false).After!.Children);
                numericCalls = 0;
                var display = ProjectionPresentation.ChangeDisplay(row.Source,context,rules,rules)!;
                Assert.Equal((before is VariantProbeValue<double>.Value ? 1 : 0)
                    + (after is VariantProbeValue<double>.Value ? 1 : 0),numericCalls);
                Assert.Equal(before is not null && after is not null,display.HasDisplayCollision);
            }
            Assert.Equal(1,a.Reads);
            Assert.Equal(1,b.Reads);
        }
    }

    private sealed class VariantComparer(IEqualityComparer<double> basic) : IEqualityComparer<VariantProbeValue<double>?>
    {
        public bool Equals(VariantProbeValue<double>? a,VariantProbeValue<double>? b) =>
            a is VariantProbeValue<double>.Value x && b is VariantProbeValue<double>.Value y
                ? basic.Equals(x.Data,y.Data) : object.Equals(a,b);
        public int GetHashCode(VariantProbeValue<double>? value) =>
            value is VariantProbeValue<double>.Value v ? basic.GetHashCode(v.Data) : value?.GetHashCode() ?? 0;
    }

    private sealed class IntegralBucket : IEqualityComparer<double>
    {
        public bool Equals(double a,double b) => Math.Floor(a).Equals(Math.Floor(b));
        public int GetHashCode(double value) => Math.Floor(value).GetHashCode();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Typed_comparer_adapter_reuses_existing_equality_and_null_ancestor_is_distinct(bool reflection)
    {
        var builder = InspectionOptions.CreateBuilder();
        builder.For<VariantProbeValue<double>?>().Equality(new VariantComparer(new IntegralBucket()),"bucket-v1");
        var catalog = Catalog(reflection,builder.Build());
        var selection = catalog.Prepare("auto:m:Result");
        var left = catalog.Open(new(new VariantProbeValue<double>.Value(1.1)));
        var right = catalog.Open(new(new VariantProbeValue<double>.Value(1.9)));
        Assert.False(catalog.CompareSelected(left,right,[selection]).HasChanges);
        var text = catalog.Open(new(new VariantProbeValue<double>.Text("1")));
        Assert.True(catalog.CompareSelected(left,text,[selection]).HasChanges);
        Assert.Equal(CatalogPlan<VariantProbeRoot>.Status.NullAncestor,
            Assert.Single(selection.Read(catalog.Open(null!))).Status);
        Assert.Equal(CatalogPlan<VariantProbeRoot>.Status.Present,
            Assert.Single(selection.Read(catalog.Open(new(null)))).Status);
    }
}
