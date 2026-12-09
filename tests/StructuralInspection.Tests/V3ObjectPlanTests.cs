using System.Globalization;
using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Delta = StructuralInspection.V3.Change;

namespace StructuralInspection.Tests;

public sealed class V3ObjectPlanTests
{
    public sealed record Child(int Count);
    public sealed record Model(string Name, Child? Detail);
    private static readonly GeneratedSchema<string> Text = GeneratedSchema<string>.Scalar(
        value => InspectionRuntime.InspectScalar(value, null, null));
    private static readonly GeneratedSchema<int> Number = GeneratedSchema<int>.Scalar(
        value => InspectionRuntime.InspectScalar(value, null, null));
    private static readonly GeneratedSchema<Child?> ChildSchema = GeneratedSchema<Child?>.Object(
        GeneratedMember<Child?>.Create(new Member("Count", "Count", typeof(Child)), x => x!.Count, () => Number));
    private static readonly GeneratedSchema<Model> Schema = GeneratedSchema<Model>.Object(
        GeneratedMember<Model>.Create(new Member("Name", "Name", typeof(Model)), x => x.Name, () => Text),
        GeneratedMember<Model>.Create<Child?>(new Member("Detail", "Detail", typeof(Model)), x => x.Detail,
            () => ChildSchema));

    [Fact]
    public void Bound_generated_and_reflection_plans_produce_v3_nodes_and_equal_changes()
    {
        var builder = InspectionOptions.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        var options = builder.Build();
        Model before = new("ABC", new(1)), after = new("abc", new(2));
        var b = Schema.InspectV3(before, options);
        var a = Schema.InspectV3(after, options);
        Assert.Equal(b, ReflectionInspection.InspectV3(before, options));
        Assert.Equal(a, ReflectionInspection.InspectV3(after, options));
        Assert.Equal(typeof(Model), Assert.IsType<Node.Group>(b).DeclaredType);
        var expected = b.Diff(a).ToArray();
        Assert.Equal(expected, Schema.DiffV3(before, after, options).ToArray());
        Assert.Equal(expected, ReflectionInspection.DiffV3(before, after, options).ToArray());
        var change = Assert.IsType<Delta.Modified>(Assert.Single(expected));
        Assert.Equal(new[] { "Detail", "Count" }, change.Path.Cast<Segment.Member>().Select(x => x.Id).ToArray());
        var absent = new Model("abc", null);
        Assert.Equal(a.Diff(Schema.InspectV3(absent, options)).ToArray(),
            Schema.DiffV3(after, absent, options).ToArray());
        Assert.Equal(Schema.DiffV3(after, absent, options).ToArray(),
            ReflectionInspection.DiffV3(after, absent, options).ToArray());
    }

    public sealed class LazyModel(int first)
    {
        public int A => first;
        public int Z => throw new InvalidOperationException("Unchanged suffix must not be read.");
    }

    [Fact]
    public void Bound_object_direct_diff_can_short_circuit_before_later_getters()
    {
        var schema = GeneratedSchema<LazyModel>.Object(
            GeneratedMember<LazyModel>.Create(new Member("A", "A", typeof(LazyModel)), x => x.A, () => Number),
            GeneratedMember<LazyModel>.Create(new Member("Z", "Z", typeof(LazyModel)), x => x.Z, () => Number));
        var before = new LazyModel(1);
        var after = new LazyModel(2);
        Assert.True(schema.DiffV3(before, after).Any());
        Assert.True(ReflectionInspection.DiffV3(before, after).Any());
    }

    [Fact]
    public void Presentation_metadata_is_preserved_but_not_evaluated_by_inspection_or_diff()
    {
        int labels = 0, formats = 0;
        var name = new Member("Name", "Name", typeof(Model), () => "Label", _ => { labels++; return "Label"; });
        var text = GeneratedSchema<string>.Scalar(value => InspectionRuntime.InspectScalar(value,
            (_, _) => { formats++; return "Text"; }, null));
        var schema = GeneratedSchema<Model>.Object(GeneratedMember<Model>.Create(name, x => x.Name, () => text));
        var b = schema.InspectV3(new("a", null));
        var a = schema.InspectV3(new("b", null));
        var change = Assert.IsType<Delta.Modified>(Assert.Single(schema.DiffV3(new("a", null), new("b", null))));
        Assert.Equal(b.Diff(a).ToArray(), new Delta[] { change });
        Assert.Equal(0, labels);
        Assert.Equal(0, formats);
        var member = Assert.IsType<Segment.Member>(change.After.Segment);
        Assert.Equal("Label", member.Label!(CultureInfo.InvariantCulture));
        var scalar = Assert.IsType<Node.Scalar>(change.After);
        Assert.Equal("Text", scalar.Formatter!(scalar.Value, CultureInfo.InvariantCulture));
        Assert.Equal(1, labels);
        Assert.Equal(1, formats);
    }
}
