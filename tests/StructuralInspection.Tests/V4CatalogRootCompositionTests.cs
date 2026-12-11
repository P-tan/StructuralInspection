using System.Globalization;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CompositionBaseView(MappedViewInput source)
{
    internal int Reads;
    public double Area {get {Reads++;return source.Flow;}}
    public IReadOnlyList<MappedViewRow> Rows=>source.Rows;
    public double Unselected=>throw new InvalidOperationException("Unselected base getter.");
}

[GenerateInspection]
public sealed class CompositionExtensionView(MappedViewInput source)
{
    internal int Reads;
    public double Area {get {Reads++;return source.Flow*2;}}
    public double Volume=>source.Flow*source.Duration;
    public IReadOnlyList<MappedViewRow> Rows=>source.Rows;
    public double Unselected=>throw new InvalidOperationException("Unselected extension getter.");
}

public sealed class V4CatalogRootCompositionTests
{
    private static CatalogPlan<T> Create<T>(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<T>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    private const string Base="method";
    private const string Extension="metrics/追加";
    private const string Area="auto:m:Area";
    private static string Id(string catalogId,string fieldId)=>CatalogPlan<MappedViewInput>.Qualify(new FieldReference(new(catalogId), new(fieldId)));
    private static MappedViewInput Input(double flow,double area)=>new(flow,3,[new("x",area)]);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Namespace_composition_is_static_order_independent_and_additive(bool reflection)
    {
        int maps=0;
        var original=Create<CompositionBaseView>(reflection).MapSource<MappedViewInput>(source=>
        {maps++;return new(source);});
        var extension=Create<CompositionExtensionView>(reflection).MapSource<MappedViewInput>(source=>
        {maps++;return new(source);});
        var combined=CatalogPlan<MappedViewInput>.Compose((Base,original),(Extension,extension));
        var reversed=CatalogPlan<MappedViewInput>.Compose((Extension,extension),(Base,original));
        Assert.Equal(original.Fields.Count+extension.Fields.Count,combined.Fields.Count);
        Assert.Equal(combined.Fields.Select(f=>f.Id),reversed.Fields.Select(f=>f.Id));
        Assert.Contains(original.Fields,f=>f.Id==Area);
        Assert.Contains(combined.Fields,f=>f.Id==Id(Base,Area));
        Assert.Contains(combined.Fields,f=>f.Id==Id(Extension,Area));
        Assert.NotEqual(Id("a/b","c"),Id("a","b/c"));
        var manifest=combined.CreateManifest("report",f=>new(f.Type.Name,false),
            _=>new("string","ordinal",null,null));
        var candidate=reversed.CreateManifest("report",f=>new(f.Type.Name,false),
            _=>new("string","ordinal",null,null));
        Assert.Empty(manifest.CheckCompatibility(candidate));
        var repeat=Assert.Single(manifest.Fields,f=>f.Id==Id(Extension,"auto:m:Rows/e/m:Area"));
        Assert.Equal(Id(Extension,"auto:m:Rows"),Assert.Single(repeat.Scopes).Id);
        Assert.Throws<ArgumentException>(()=>CatalogPlan<MappedViewInput>.Compose((Base,original),(Base,extension)));
        Assert.Throws<ArgumentException>(()=>CatalogPlan<MappedViewInput>.Compose(("",original)));
        Assert.Throws<ArgumentException>(()=>CatalogPlan<MappedViewInput>.Compose());
        Assert.Throws<ArgumentException>(()=>combined.Prepare(Area));
        Assert.Equal(0,maps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selection_comparison_projection_and_field_formatting_share_component_values(bool reflection)
    {
        var originals=new List<CompositionBaseView>();
        var extensions=new List<CompositionExtensionView>();
        var original=Create<CompositionBaseView>(reflection).MapSource<MappedViewInput>(source=>
        {var v=new CompositionBaseView(source);originals.Add(v);return v;});
        var extension=Create<CompositionExtensionView>(reflection).MapSource<MappedViewInput>(source=>
        {var v=new CompositionExtensionView(source);extensions.Add(v);return v;});
        var combined=CatalogPlan<MappedViewInput>.Compose((Base,original),(Extension,extension));
        var baseArea=combined.Prepare(Id(Base,Area));
        var extraArea=combined.Prepare(Id(Extension,Area));
        var extraRow=combined.Prepare(Id(Extension,"auto:m:Rows/e/m:Area"),
            new CatalogPlan<MappedViewInput>.Binding.ByKey(Id(Extension,"auto:m:Rows"),typeof(string),"x"));
        var before=combined.Open(Input(2,10));
        var after=combined.Open(Input(3,20));
        var comparison=combined.CompareSelected(before,after,[baseArea,extraArea,extraRow]);
        Assert.Empty(originals);
        Assert.Empty(extensions);
        var baseValue=Assert.Single(baseArea.Read(before));
        Assert.Equal(2d,Assert.IsType<InspectionNode.Scalar>(baseValue.Node).Value);
        Assert.Single(originals);
        Assert.Empty(extensions);
        var extraValue=Assert.Single(extraArea.Read(before));
        Assert.Equal(4d,Assert.IsType<InspectionNode.Scalar>(extraValue.Node).Value);
        Assert.Single(extensions);
        Assert.Equal(10d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(extraRow.Read(before)).Node).Value);
        Assert.Single(extensions);
        var changes=comparison.Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(3,changes.Length);
        Assert.Contains(changes,c=>ReferenceEquals(c.Before,baseValue.Node));
        Assert.Contains(changes,c=>ReferenceEquals(c.Before,extraValue.Node));
        Assert.Equal(2,originals.Count);
        Assert.Equal(2,extensions.Count);
        Assert.All(originals,v=>Assert.Equal(1,v.Reads));
        Assert.All(extensions,v=>Assert.Equal(1,v.Reads));
        var configuration=combined.BindFieldFormatters(new Dictionary<string,CatalogFieldFormatter>
        {
            [Id(Base,Area)]=CatalogFieldFormatter.Ordinary<double>((v,c)=>"base:"+v.ToString(c.Culture)),
            [Id(Extension,Area)]=CatalogFieldFormatter.Ordinary<double>((v,c)=>"ext:"+v.ToString(c.Culture))
        });
        var projection=comparison.Project(changesOnly:false);
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        var baseGroup=Assert.Single(projection.After!.Children,r=>r.Origin.Node.Segment is PathSegment.Member m&&m.OriginalName==Base);
        var extensionGroup=Assert.Single(projection.After.Children,r=>r.Origin.Node.Segment is PathSegment.Member m&&m.OriginalName==Extension);
        var b=Assert.Single(baseGroup.Children);
        var e=Assert.Single(extensionGroup.Children,r=>r.Origin.Node.Segment is PathSegment.Member {Id:"Area"});
        Assert.Equal("base:3",b.GetDisplayValue(context,configuration));
        Assert.Equal("ext:6",e.GetDisplayValue(context,configuration));
        Assert.Equal("ext:4",e.GetChangeDisplay(context,configuration)!.Before);
        Assert.All(originals,v=>Assert.Equal(1,v.Reads));
        Assert.All(extensions,v=>Assert.Equal(1,v.Reads));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Extension_only_selection_does_not_evaluate_other_component(bool reflection)
    {
        var original=Create<CompositionBaseView>(reflection).MapSource<MappedViewInput>(
            _=>throw new InvalidOperationException("Must not map base."));
        int maps=0;
        var extension=Create<CompositionExtensionView>(reflection).MapSource<MappedViewInput>(source=>
        {maps++;return new(source);});
        var combined=CatalogPlan<MappedViewInput>.Compose((Base,original),(Extension,extension));
        var area=combined.Prepare(Id(Extension,Area));
        var volume=combined.Prepare(Id(Extension,"auto:m:Volume"));
        var comparison=combined.CompareSelected(combined.Open(Input(2,10)),combined.Open(Input(3,20)),[area,volume]);
        Assert.Equal(0,maps);
        Assert.Equal(2,comparison.Changes.Count());
        Assert.Equal(2,maps);
        Assert.Equal(2,comparison.Project().Changes.Count());
        Assert.Equal(2,maps);
    }
}
