using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4ExplicitCatalogIdTests
{
    [GenerateInspection]
    public sealed record OldModel(double Area,IReadOnlyList<MappedViewRow> Rows);
    [GenerateInspection]
    public sealed record NewModel(Results Result,IReadOnlyList<MappedViewRow> Peaks);
    public sealed record Results(double IntegratedArea);

    private static CatalogPlan<T> Create<T>(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<T>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }
    private static CatalogValueContract Value(Type type)=>new(type==typeof(double)?"double":"string",false);
    private static CatalogKeyContract Key()=>new("string","ordinal-v1","string",1);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Absolute_ids_preserve_old_manifest_and_tokens_after_member_and_scope_moves(bool reflection)
    {
        var old=Create<OldModel>(reflection);
        var current=Create<NewModel>(reflection);
        var map=new Dictionary<string,string>
        {
            ["auto:m:Result/m:IntegratedArea"]="auto:m:Area",
            ["auto:m:Peaks"]="auto:m:Rows",
            ["auto:m:Peaks/e"]="auto:m:Rows/e",
            ["auto:m:Peaks/e/m:Id"]="auto:m:Rows/e/m:Id",
            ["auto:m:Peaks/e/m:Area"]="auto:m:Rows/e/m:Area"
        };
        var rebound=current.BindIds(map);
        map.Clear();
        var baseline=old.CreateManifest("analysis",f=>Value(f.Type),_=>Key());
        Assert.Empty(baseline.CheckCompatibility(rebound.CreateManifest("analysis",f=>Value(f.Type),_=>Key())));
        Assert.NotEmpty(baseline.CheckCompatibility(current.CreateManifest("analysis",f=>Value(f.Type),_=>Key())));
        Assert.Contains(rebound.Groups,g=>g.Id=="auto:m:Rows"&&g.Kind==CatalogKind.KeyedSequence);
        var direct=rebound.Prepare("auto:m:Area");
        var row=rebound.PrepareTokens("auto:m:Rows/e/m:Area",[
            new CatalogPlan<NewModel>.PersistedBinding.ByToken("auto:m:Rows",new("string",1,"x"))]);
        var session=rebound.Open(new(new(42),[new("x",12)]));
        var a=Assert.Single(direct.Read(session));
        var b=Assert.Single(row.Read(session));
        Assert.Equal(42d,Assert.IsType<InspectionNode.Scalar>(a.Node).Value);
        Assert.Equal(12d,Assert.IsType<InspectionNode.Scalar>(b.Node).Value);
        Assert.Equal(new[]{"Result","IntegratedArea"},a.Path.OfType<PathSegment.Member>().Select(p=>p.Id));
        Assert.Equal(new[]{"Peaks","Area"},b.Path.OfType<PathSegment.Member>().Select(p=>p.Id));
        var after=rebound.Open(new(new(43),[new("x",13)]));
        Assert.Equal(2,rebound.CompareSelected(session,after,[direct,row]).Changes.Count());
        Assert.Throws<ArgumentException>(()=>rebound.Prepare("auto:m:Peaks/e/m:Area"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Id_binding_is_simultaneous_and_rejects_all_cross_kind_collisions(bool reflection)
    {
        var catalog=Create<NewModel>(reflection);
        Assert.Same(catalog,catalog.BindIds(new Dictionary<string,string>()));
        Assert.Throws<ArgumentException>(()=>catalog.BindIds(new Dictionary<string,string>{{"unknown","id"}}));
        Assert.Throws<ArgumentException>(()=>catalog.BindIds(new Dictionary<string,string>{{"auto:m:Result"," "}}));
        Assert.Throws<ArgumentException>(()=>catalog.BindIds(new Dictionary<string,string>{{"auto:m:Result/m:IntegratedArea","auto:m:Result"}}));
        Assert.Throws<ArgumentException>(()=>catalog.BindIds(new Dictionary<string,string>{{"auto:m:Result","auto:m:Peaks"}}));
        Assert.Throws<ArgumentException>(()=>catalog.BindIds(new Dictionary<string,string>{{"auto:m:Peaks/e/m:Id","auto:m:Peaks/e/m:Area"}}));
        var swapped=catalog.BindIds(new Dictionary<string,string>{
            ["auto:m:Result/m:IntegratedArea"]="auto:m:Peaks/e/m:Area",
            ["auto:m:Peaks/e/m:Area"]="auto:m:Result/m:IntegratedArea"});
        Assert.Single(swapped.Prepare("auto:m:Peaks/e/m:Area").Read(swapped.Open(new(new(1),[]))));
    }
}
