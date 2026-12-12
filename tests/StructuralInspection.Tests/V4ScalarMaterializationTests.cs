using System.Globalization;
using Xunit;
using Scalar = StructuralInspection.InspectionNode.Scalar;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ScalarMaterializationRoot(
    IReadOnlyList<ScalarMaterializationRow> Rows,
    [property: PresentationFormatter(typeof(NullableFormatter), Target = PresentationFormatTarget.Element)]
    IReadOnlyList<double?> Values);

public sealed record ScalarMaterializationRow([property: InspectionKey] int Id, LocalizedMode? Mode);

public sealed class V4ScalarMaterializationTests
{
    private static (Scalar Before, Scalar After) ReadChangedScalars(Comparison comparison, InspectionPath path)
    {
        Assert.True(comparison.Before.TryGetNode(path, out var before));
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(path, change.Path);
        Assert.Same(before, change.Before);
        Assert.True(comparison.After.TryGetNode(path, out var after));
        Assert.Same(after, change.After);
        return (Assert.IsType<Scalar>(before), Assert.IsType<Scalar>(after));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Keyed_row_keeps_nullable_enum_type_and_default_labels(bool reflection)
    {
        var left = new ScalarMaterializationRoot([new(7, LocalizedMode.Enabled)], []);
        var right = new ScalarMaterializationRoot([new(7, null)], []);
        var comparison = reflection ? ReflectionInspection.CompareStructure(left, right) : left.CompareStructure(right);
        var path = InspectionPath.Root.Append(new PathSegment.Member("Rows"))
            .Append(PathSegment.Key.Create(7)).Append(new PathSegment.Member("Mode"));

        var (before, after) = ReadChangedScalars(comparison, path);
        Assert.Equal(Scalar.Create<LocalizedMode?>(new PathSegment.Member("Mode"), LocalizedMode.Enabled), before);
        Assert.Equal(Scalar.Create<LocalizedMode?>(new PathSegment.Member("Mode"), null), after);
        Assert.Equal("有効", before.RenderValue(CultureInfo.GetCultureInfo("ja-JP")));
        Assert.Equal("Enabled label", before.RenderValue(CultureInfo.GetCultureInfo("en-US")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Positional_values_keep_explicit_equality_and_element_formatter(bool reflection)
    {
        static double? Magnitude(double? value) => value is double n ? Math.Abs(n) : null;
        var comparer = EqualityComparer<double?>.Create(
            (x, y) => Nullable.Equals(Magnitude(x), Magnitude(y)), x => Magnitude(x).GetHashCode());
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<double?>().Equality(comparer, "magnitude");
        var options = builder.Build();
        var left = new ScalarMaterializationRoot([], new double?[] { 1, null });
        var right = new ScalarMaterializationRoot([], new double?[] { -1, 2.5 });
        var comparison = reflection ? ReflectionInspection.CompareStructure(left, right, options) : left.CompareStructure(right, options);
        var index = new PathSegment.Index(1);
        var path = InspectionPath.Root.Append(new PathSegment.Member("Values")).Append(index);

        var (before, after) = ReadChangedScalars(comparison, path);
        Assert.Equal(Scalar.Create<double?>(index, null, comparer, "magnitude"), before);
        Assert.Equal(Scalar.Create<double?>(index, -2.5, comparer, "magnitude"), after);
        Assert.Equal("missing", before.RenderValue(CultureInfo.InvariantCulture));
        Assert.Equal("2,5", after.RenderValue(CultureInfo.GetCultureInfo("fr-FR")));
    }
}
