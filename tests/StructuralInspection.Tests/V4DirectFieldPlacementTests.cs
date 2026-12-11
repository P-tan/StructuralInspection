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
        string Id(string name)=>CatalogPlan<CatalogMountRoot>.Qualify(new FieldReference(new("metrics"), new("auto:m:"+name)));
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
