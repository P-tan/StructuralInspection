using System.Globalization;
using StructuralInspection.Generated;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;
using Delta = StructuralInspection.Change;

namespace StructuralInspection.Tests;

public sealed class V3ObjectPlanTests
{
    public sealed record Child(int Count);
    public sealed record Model(string Name, Child? Detail);
    private static readonly GeneratedSchema<string> Text = GeneratedSchema<string>.Scalar(null,null,null);
    private static readonly GeneratedSchema<int> Number = GeneratedSchema<int>.Scalar(null,null,null);
    private static readonly GeneratedSchema<Child?> ChildSchema = GeneratedSchema<Child?>.Object(
        GeneratedMember<Child?>.Create(new PathSegment.Member("Count", "Count", typeof(Child)), x => x!.Count, () => Number));
    private static readonly GeneratedSchema<Model> Schema = GeneratedSchema<Model>.Object(
        GeneratedMember<Model>.Create(new PathSegment.Member("Name", "Name", typeof(Model)), x => x.Name, () => Text),
        GeneratedMember<Model>.Create<Child?>(new PathSegment.Member("Detail", "Detail", typeof(Model)), x => x.Detail,
            () => ChildSchema));

    [Fact]
    public void Default_catalog_does_not_leak_the_first_id_into_another_namespace()
    {
        var schema = GeneratedSchema<Child>.Object(
            GeneratedMember<Child>.Create(new PathSegment.Member("Count"), x => x.Count, () => Number));
        var first = schema.CreateFieldCatalog(new("one"));
        var second = schema.CreateFieldCatalog(new("two"));
        var again = schema.CreateFieldCatalog(new("one"));
        Assert.Same(Assert.Single(first.EnumerateFields()), Assert.Single(again.EnumerateFields()));
        Assert.Equal(new CatalogId("two"), Assert.Single(second.EnumerateFields()).Reference.CatalogId);
        Assert.False(second.TryGetField(Assert.Single(first.EnumerateFields()).Reference, out _));
    }

    [Fact]
    public void Bound_generated_and_reflection_plans_produce_v3_nodes_and_equal_changes()
    {
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
        var options = builder.Build();
        Model before = new("ABC", new(1)), after = new("abc", new(2));
        var b = Schema.Inspect(before, options);
        var a = Schema.Inspect(after, options);
        Assert.Equal(b, ReflectionInspection.Inspect(before, options));
        Assert.Equal(a, ReflectionInspection.Inspect(after, options));
        Assert.Equal(typeof(Model), Assert.IsType<Node.Group>(b).DeclaredType);
        var expected = b.CompareStructure(a).Changes.ToArray();
        Assert.Equal(expected, Schema.CompareStructure(before, after, options).Changes.ToArray());
        Assert.Equal(expected, ReflectionInspection.CompareStructure(before, after, options).Changes.ToArray());
        var change = Assert.IsType<Delta.Modified>(Assert.Single(expected));
        Assert.Equal(new[] { "Detail", "Count" }, change.Path.Cast<Segment.Member>().Select(x => x.Id).ToArray());
        var absent = new Model("abc", null);
        Assert.Equal(a.CompareStructure(Schema.Inspect(absent, options)).Changes.ToArray(),
            Schema.CompareStructure(after, absent, options).Changes.ToArray());
        Assert.Equal(Schema.CompareStructure(after, absent, options).Changes.ToArray(),
            ReflectionInspection.CompareStructure(after, absent, options).Changes.ToArray());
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
            GeneratedMember<LazyModel>.Create(new PathSegment.Member("A", "A", typeof(LazyModel)), x => x.A, () => Number),
            GeneratedMember<LazyModel>.Create(new PathSegment.Member("Z", "Z", typeof(LazyModel)), x => x.Z, () => Number));
        var before = new LazyModel(1);
        var after = new LazyModel(2);
        Assert.True(schema.CompareStructure(before, after).HasChanges);
        Assert.True(ReflectionInspection.CompareStructure(before, after).HasChanges);
    }

    [Fact]
    public void Presentation_metadata_is_preserved_but_not_evaluated_by_inspection_or_diff()
    {
        int labels = 0, formats = 0;
        var name = new PathSegment.Member("Name", "Name", typeof(Model), _ => { labels++; return "Label"; });
        var text = GeneratedSchema<string>.Scalar(null,
            (_, _) => { formats++; return "Text"; }, null);
        var schema = GeneratedSchema<Model>.Object(GeneratedMember<Model>.Create(name, x => x.Name, () => text));
        var b = schema.Inspect(new("a", null));
        var a = schema.Inspect(new("b", null));
        var change = Assert.IsType<Delta.Modified>(Assert.Single(schema.CompareStructure(new("a", null), new("b", null)).Changes));
        Assert.Equal(b.CompareStructure(a).Changes.ToArray(), new Delta[] { change });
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
