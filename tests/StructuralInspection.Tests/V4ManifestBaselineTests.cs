using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ManifestBaselineModel(
    [property:InspectionId("Flow")]double FlowRate,
    IReadOnlyList<MappedViewRow> Rows,
    double Added);

public sealed class V4ManifestBaselineTests
{
    private static string Fixture()=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures","field-catalog-v1.json"));
    private static CatalogPlan<ManifestBaselineModel> Create(bool reflection,InspectionConfiguration? configuration=null)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<ManifestBaselineModel>(configuration);
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<ManifestBaselineModel>));
        return Assert.IsType<GeneratedSchema<ManifestBaselineModel>>(descriptor.GetValue(null)).CreateCatalogPlan(configuration);
    }
    private static CatalogValueContract Value(CatalogPlan<ManifestBaselineModel>.Definition f)
        =>f.Id switch
        {
            "auto:m:Flow"=>new("double",false,meaningId:"pump-flow-v1",unitId:"mL/min"),
            "auto:m:Rows/e/m:Area"=>new("double",false,meaningId:"peak-area-v1",unitId:"mAU*s"),
            _=>new(f.Type==typeof(double)?"double":"string",false)
        };
    private static CatalogKeyContract Key(CatalogPlan<ManifestBaselineModel>.Step _)
        =>new("string","ordinal-v1","string",1);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Frozen_baseline_accepts_addition_and_explicit_member_id_preserving_rename(bool reflection)
    {
        var baseline=CatalogManifestSnapshot.Read(Fixture());
        var catalog=Create(reflection);
        var current=catalog.CreateManifest("method",Value,Key);
        Assert.Equal(3,baseline.Fields.Length);
        Assert.Equal(4,current.Fields.Length);
        Assert.Empty(baseline.CheckCompatibility(current));
        var serialized=CatalogManifestSnapshot.Write(current);
        Assert.Equal(serialized,CatalogManifestSnapshot.Write(CatalogManifestSnapshot.Read(serialized)));
        var reordered=new CatalogManifest(current.CatalogId,
            System.Collections.Immutable.ImmutableArray.CreateRange(current.Fields.Reverse()));
        Assert.Equal(serialized,CatalogManifestSnapshot.Write(reordered));
        // A persisted field ID and key token from v1 remain executable.
        var flow=catalog.Prepare("auto:m:Flow");
        var area=catalog.PrepareTokens("auto:m:Rows/e/m:Area",[
            new CatalogPlan<ManifestBaselineModel>.PersistedBinding.ByToken("auto:m:Rows",new("string",1,"x"))]);
        var session=catalog.Open(new(2,[new("x",42)],99));
        Assert.Equal(2d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(flow.Read(session)).Node).Value);
        Assert.Equal(42d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(area.Read(session)).Node).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Frozen_baseline_detects_removed_id_unit_meaning_and_key_contract_changes(bool reflection)
    {
        var baseline=CatalogManifestSnapshot.Read(Fixture());
        var catalog=Create(reflection);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ManifestBaselineModel>().Member(x=>x.FlowRate).Ignore();
        var removed=Create(reflection,builder.Build()).CreateManifest("method",Value,Key);
        var deletion=Assert.Single(baseline.CheckCompatibility(removed));
        Assert.Equal(new CatalogManifest.Difference(CatalogManifest.DifferenceKind.MissingField,"auto:m:Flow"),deletion);
        foreach(var changed in new[]{
            new CatalogValueContract("double",false,meaningId:"pump-flow-v2",unitId:"mL/min"),
            new CatalogValueContract("double",false,meaningId:"pump-flow-v1",unitId:"uL/min")})
        {
            var candidate=catalog.CreateManifest("method",f=>f.Id=="auto:m:Flow"?changed:Value(f),Key);
            Assert.Equal(new CatalogManifest.Difference(CatalogManifest.DifferenceKind.ValueContract,"auto:m:Flow"),
                Assert.Single(baseline.CheckCompatibility(candidate)));
        }
        var keyChanged=catalog.CreateManifest("method",Value,_=>new("string","ordinal-v2","string",2));
        Assert.Equal(2,baseline.CheckCompatibility(keyChanged).Length);
        Assert.All(baseline.CheckCompatibility(keyChanged),
            d=>Assert.Equal(CatalogManifest.DifferenceKind.ScopeContract,d.Kind));
    }

    [Fact]
    public void Unknown_versions_kinds_duplicate_properties_and_inconsistent_scopes_are_rejected()
    {
        var json=Fixture();
        Assert.Throws<NotSupportedException>(()=>CatalogManifestSnapshot.Read(json.Replace("\"formatVersion\": 1","\"formatVersion\": 3",StringComparison.Ordinal)));
        Assert.Throws<NotSupportedException>(()=>CatalogManifestSnapshot.Read(json.Replace("keyed-sequence","unknown-kind",StringComparison.Ordinal)));
        Assert.Throws<FormatException>(()=>CatalogManifestSnapshot.Read(json.Replace("\"catalogId\": \"method\"","\"catalogId\": \"method\", \"catalogId\": \"duplicate\"",StringComparison.Ordinal)));
        Assert.Throws<FormatException>(()=>CatalogManifestSnapshot.Read(json.Replace("\"catalogId\": \"method\"","\"catalogId\": \"method\", \"unknown\": true",StringComparison.Ordinal)));
        int index=json.IndexOf("ordinal-v1",StringComparison.Ordinal);
        Assert.True(index>=0);
        Assert.Throws<FormatException>(()=>CatalogManifestSnapshot.Read(json[..index]+"ordinal-v2"+json[(index+"ordinal-v1".Length)..]));
    }
}
