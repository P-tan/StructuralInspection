using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4GeneralElementSlotTests
{
    [GenerateInspection]
    public sealed record Model(IReadOnlyDictionary<string,Bucket> Buckets,IReadOnlyList<Row?> Rows,IReadOnlySet<Row> Set);
    public sealed record Bucket(IReadOnlyDictionary<string,Row> Rows);
    public sealed record Detail(double Area);
    public sealed record Row(string Id,Detail Detail);
    [GenerateInspection]
    public sealed record View(double Score);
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
    public void Nested_map_value_extension_and_multiple_views_share_original_scope(bool reflection)
    {
        var original=Create<Model>(reflection);
        int first=0,second=0;
        var view=Create<View>(reflection);
        var a=view.MapSource<Row>(r=>{first++;return new(r.Detail.Area*2);});
        var b=view.MapSource<Row>(r=>{second++;return new(r.Detail.Area*3);});
        const string outer="auto:m:Buckets", inner="auto:m:Buckets/e/m:Rows";
        var mounted=original.MountElement(inner,"a",a).MountElement(inner,"b",b);
        Model Input(double value)=>new(new Dictionary<string,Bucket>(StringComparer.OrdinalIgnoreCase)
        {
            ["X"]=new(new Dictionary<string,Row>(StringComparer.OrdinalIgnoreCase){{"Y",new("r",new(value))}})
        },[],new HashSet<Row>());
        CatalogPlan<Model>.Binding[] bindings=[
            new CatalogPlan<Model>.Binding.ByKey(outer,typeof(string),"x"),
            new CatalogPlan<Model>.Binding.ByKey(inner,typeof(string),"y")];
        var one=mounted.Prepare(CatalogPlan<Model>.Qualify(new FieldReference(new("a"), new("auto:m:Score"))),bindings);
        var two=mounted.Prepare(CatalogPlan<Model>.Qualify(new FieldReference(new("b"), new("auto:m:Score"))),bindings);
        var left=mounted.Open(Input(2));var right=mounted.Open(Input(4));
        Assert.Equal(4d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(one.Read(left)).Node).Value);
        Assert.Equal(1,first);Assert.Equal(0,second);
        Assert.Equal(6d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(two.Read(left)).Node).Value);
        Assert.Equal(2,mounted.CompareSelected(left,right,[one,two]).Changes.OfType<Change.Modified>().Count());
        Assert.Equal(2,first);Assert.Equal(2,second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nonflat_positional_rows_and_null_ancestor_do_not_force_other_mapper_calls(bool reflection)
    {
        int maps=0;
        var view=Create<View>(reflection).MapSource<Row>(r=>{maps++;return new(r.Detail.Area);});
        var mounted=Create<Model>(reflection).MountElement("auto:m:Rows","extra",view);
        var source=mounted.Open(new(new Dictionary<string,Bucket>(),[null,new("x",new(3))],new HashSet<Row>()));
        var all=mounted.Prepare(CatalogPlan<Model>.Qualify(new FieldReference(new("extra"), new("auto:m:Score"))),
            new CatalogPlan<Model>.Binding.All("auto:m:Rows"));
        var results=all.Read(source).ToArray();
        Assert.Equal(2,results.Length);
        Assert.Null(results[0].Node);
        Assert.Equal(3d,Assert.IsType<InspectionNode.Scalar>(results[1].Node).Value);
        Assert.Equal(1,maps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Set_uses_original_element_identity(bool reflection)
    {
        int maps=0;
        var view=Create<View>(reflection).MapSource<Row>(r=>{maps++;return new(r.Detail.Area);});
        var mounted=Create<Model>(reflection).MountElement("auto:m:Set","extra",view);
        var element=new Row("x",new(4));
        var source=mounted.Open(new(new Dictionary<string,Bucket>(),[],new HashSet<Row>{element}));
        var selection=mounted.Prepare(CatalogPlan<Model>.Qualify(new FieldReference(new("extra"), new("auto:m:Score"))),
            new CatalogPlan<Model>.Binding.ByKey("auto:m:Set",typeof(Row),element));
        Assert.Equal(4d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(selection.Read(source)).Node).Value);
        Assert.Equal(1,maps);
    }
}
