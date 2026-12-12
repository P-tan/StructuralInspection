using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4DirectFieldPlacementTests
{
    private static CatalogPlan<T> Create<T>(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<T>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    private static string Id(string name)
        => CatalogPlan<CatalogMountRoot>.Qualify(new FieldReference(new("metrics"), new("auto:m:" + name)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_parent_remains_a_single_null_node_and_skips_direct_fields(bool reflection)
    {
        var extra = Create<CatalogMountMetrics>(reflection).MapSource<CatalogMountRoot>(
            _ => throw new InvalidOperationException("A null parent has no metrics."));
        var plan = Create<CatalogMountRoot>(reflection).MountDirectFields("auto:m:Pump", "metrics",
            extra, "auto:m:Flow", "auto:m:Volume");
        var selected = new CatalogPlan<CatalogMountRoot>.PreparedBatch(plan,
            [plan.Prepare(Id("Flow")), plan.Prepare(Id("Volume"))]);
        var input = new CatalogMountRoot(null);
        var session = plan.Open(input);
        var tree = selected.Inspect(session);
        Assert.Equal(0, input.Reads);
        var parent = Assert.Single(tree.EnumerateScalars());
        Assert.Null(parent.Scalar.Value);
        Assert.Equal("Pump", Assert.IsType<PathSegment.Member>(Assert.Single(parent.Path)).Id);
        var values = selected.Read(session).ToArray();
        Assert.Equal(2, values.Length);
        Assert.All(values, item =>
        {
            Assert.Equal(CatalogPlan<CatalogMountRoot>.Status.NullAncestor, item.Result.Status);
            Assert.Equal(parent.Path, item.Result.Path);
        });
        Assert.Equal(1, input.Reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_mapper_result_fails_only_for_selected_direct_fields_and_is_shared_per_input(bool reflection)
    {
        int maps = 0;
        var extra = Create<CatalogMountMetrics>(reflection).MapSource<CatalogMountRoot>(_ =>
        {
            Interlocked.Increment(ref maps);
            return null!;
        });
        var plan = Create<CatalogMountRoot>(reflection).MountDirectFields("auto:m:Pump", "metrics",
            extra, "auto:m:Flow", "auto:m:Volume");
        var before = plan.Open(new(1));
        var after = plan.Open(new(2));
        var baseline = plan.CompareSelected(before, after, [plan.Prepare("auto:m:Pump/m:Flow")]);
        Assert.Single(baseline.Project().Changes);
        Assert.Equal(0, maps);

        var flow = plan.Prepare(Id("Flow"));
        var volume = plan.Prepare(Id("Volume"));
        var selected = new CatalogPlan<CatalogMountRoot>.PreparedBatch(plan, [flow, volume]);
        var tree = selected.Inspect(before);
        Assert.Equal(0, maps);
        Parallel.Invoke(
            () => Assert.Throws<InvalidOperationException>(() => flow.Read(before).Single()),
            () => Assert.Throws<InvalidOperationException>(() => volume.Read(before).Single()));
        Assert.Throws<InvalidOperationException>(() => tree.EnumerateScalars().First());
        Assert.Equal(1, maps);
        Assert.Throws<InvalidOperationException>(() => selected.Read(after).First());
        Assert.Equal(2, maps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Direct_fields_share_one_extension_root_and_do_not_collide_with_base_member(bool reflection)
    {
        var original=Create<CatalogMountRoot>(reflection);
        int maps=0;
        var extra=Create<CatalogMountMetrics>(reflection).MapSource<CatalogMountRoot>(root=>
        {maps++;return new(root.Pump!.Flow);});
        var mounted=original.MountDirectFields("auto:m:Pump","metrics",extra,"auto:m:Flow","auto:m:Volume");
        var flow=mounted.Prepare(Id("Flow"));
        var volume=mounted.Prepare(Id("Volume"));
        var baseline=mounted.Prepare("auto:m:Pump/m:Flow");
        var before=mounted.Open(new(1));
        var after=mounted.Open(new(2));
        Assert.Equal(1d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(baseline.Read(before)).Node).Value);
        Assert.Equal(0,maps);
        var read=Assert.Single(flow.Read(before));
        Assert.Equal(2d,Assert.IsType<InspectionNode.Scalar>(read.Node).Value);
        Assert.Equal(60d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(volume.Read(before)).Node).Value);
        Assert.Equal(1,maps);
        Assert.Equal(2,read.Path.OfType<PathSegment.Member>().Count());
        var comparison=mounted.CompareSelected(before,after,[baseline,flow,volume]);
        Assert.Equal(3,comparison.Changes.Count());
        Assert.Contains(comparison.Changes.OfType<Change.Modified>(),c=>ReferenceEquals(c.Before,read.Node));
        Assert.Equal(2,maps);
        Assert.Equal(3,Assert.Single(comparison.Project().After!.Children).Children.Count());
        Assert.Empty(original.CreateManifest("method",f=>new(f.Type.Name,false),_=>new("string","ordinal",null,null))
            .CheckCompatibility(mounted.CreateManifest("method",f=>new(f.Type.Name,false),_=>new("string","ordinal",null,null))));
        Assert.Throws<ArgumentException>(()=>mounted.MountDirectFields("auto:m:Pump","metrics",extra,"auto:m:Flow"));
    }
}
