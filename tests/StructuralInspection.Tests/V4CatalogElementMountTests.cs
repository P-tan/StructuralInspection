using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4CatalogElementMountTests
{
    [GenerateInspection]
    public sealed record Model(IReadOnlyList<Row> Rows);
    public sealed record Row([property:InspectionKey]string Id,double Area);
    [GenerateInspection]
    public sealed record Quality(double Score,double Ratio);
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
    public void Extension_shares_original_scope_and_evaluates_only_selected_elements(bool reflection)
    {
        int maps=0;
        var original=Create<Model>(reflection);
        var extension=Create<Quality>(reflection).MapSource<Row>(row=>
        {maps++;return new(row.Area*2,row.Area/2);});
        var mounted=original.MountElement("auto:m:Rows","quality",extension);
        var before=mounted.Open(new([new("a",2),new("b",3)]));
        var after=mounted.Open(new([new("a",4),new("b",5)]));
        var bind=new CatalogPlan<Model>.Binding.ByKey("auto:m:Rows",typeof(string),"a");
        var area=mounted.Prepare("auto:m:Rows/e/m:Area",bind);
        var scoreId=CatalogPlan<Model>.Qualify(new FieldReference(new("quality"), new("auto:m:Score")));
        var ratioId=CatalogPlan<Model>.Qualify(new FieldReference(new("quality"), new("auto:m:Ratio")));
        var score=mounted.Prepare(scoreId,bind);
        var ratio=mounted.Prepare(ratioId,bind);
        var comparison=mounted.CompareSelected(before,after,[area,score,ratio]);
        Assert.Equal(0,maps);
        Assert.Equal(2d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(area.Read(before)).Node).Value);
        Assert.Equal(0,maps);
        var first=Assert.Single(score.Read(before));
        Assert.Equal(4d,Assert.IsType<InspectionNode.Scalar>(first.Node).Value);
        Assert.Equal(1d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(ratio.Read(before)).Node).Value);
        Assert.Equal(1,maps);
        var changes=comparison.Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(3,changes.Length);
        Assert.Contains(changes,c=>ReferenceEquals(c.Before,first.Node));
        Assert.Equal(2,maps);
        Assert.Equal(3,comparison.Project().Changes.Count());
        Assert.Equal(2,maps);
        var manifest=mounted.CreateManifest("report",f=>new(f.Type.Name,false),_=>new("string","ordinal",null,null));
        Assert.Empty(original.CreateManifest("report",f=>new(f.Type.Name,false),
            _=>new("string","ordinal",null,null)).CheckCompatibility(manifest));
        Assert.Equal("auto:m:Rows",Assert.Single(Assert.Single(manifest.Fields,f=>f.Id==scoreId).Scopes).Id);
        Assert.Throws<ArgumentException>(()=>mounted.MountElement("auto:m:Rows","quality",extension));
        Assert.Throws<ArgumentException>(()=>original.MountElement("unknown","quality",extension));
        Assert.Throws<ArgumentException>(()=>original.MountElement("auto:m:Rows","wrong",Create<Quality>(reflection)));
    }
}
