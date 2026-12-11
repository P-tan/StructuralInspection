using System.Globalization;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CatalogMountRoot(double? flow)
{
    internal int Reads;
    public CatalogMountPump? Pump
    {
        get {Reads++;return flow is {} v?new(v):null;}
    }
    public IReadOnlyList<MappedViewRow> Rows=>throw new InvalidOperationException("Unselected rows.");
    public double Unselected=>throw new InvalidOperationException("Unselected getter.");
}
public sealed record CatalogMountPump(double Flow);

[GenerateInspection]
public sealed class CatalogMountMetrics(double flow)
{
    public double Flow=>flow*2;
    public double Volume=>flow*60;
    public double Unselected=>throw new InvalidOperationException("Unselected extension getter.");
}

public sealed class V4CatalogGroupMountTests
{
    private static CatalogPlan<T> Create<T>(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<T>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }
    private const string Parent="auto:m:Pump";
    private const string Flow="auto:m:Pump/m:Flow";
    private const string Namespace="metrics";
    private static string Id(string id)=>CatalogPlan<CatalogMountRoot>.Qualify(new FieldReference(new(Namespace), new(id)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mounted_namespace_preserves_existing_contracts_and_shares_lazy_values(bool reflection)
    {
        int maps=0;
        var original=Create<CatalogMountRoot>(reflection);
        var extension=Create<CatalogMountMetrics>(reflection).MapSource<CatalogMountRoot>(source=>
        {maps++;return new(source.Pump!.Flow);});
        var mounted=original.MountGroup(Parent,Namespace,extension);
        Assert.Contains(original.Fields,f=>f.Id==Flow);
        Assert.Equal(original.Fields.Count+extension.Fields.Count,mounted.Fields.Count);
        var oldManifest=original.CreateManifest("report",f=>new(f.Type.Name,false),
            _=>new("string","ordinal",null,null));
        var newManifest=mounted.CreateManifest("report",f=>new(f.Type.Name,false),
            _=>new("string","ordinal",null,null));
        Assert.Empty(oldManifest.CheckCompatibility(newManifest));
        var volume=mounted.Prepare(Id("auto:m:Volume"));
        var extraFlow=mounted.Prepare(Id("auto:m:Flow"));
        var baseFlow=mounted.Prepare(Flow);
        var l=new CatalogMountRoot(1);
        var r=new CatalogMountRoot(2);
        var left=mounted.Open(l);
        var right=mounted.Open(r);
        var comparison=mounted.CompareSelected(left,right,[baseFlow,extraFlow,volume]);
        Assert.Equal(0,l.Reads+r.Reads+maps);
        var baseValue=Assert.Single(baseFlow.Read(left));
        Assert.Equal(1,l.Reads);
        Assert.Equal(0,maps);
        var extraValue=Assert.Single(extraFlow.Read(left));
        Assert.Equal(2d,Assert.IsType<InspectionNode.Scalar>(extraValue.Node).Value);
        Assert.Equal(60d,Assert.IsType<InspectionNode.Scalar>(Assert.Single(volume.Read(left)).Node).Value);
        Assert.Equal(1,maps);
        var changes=comparison.Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(3,changes.Length);
        Assert.Contains(changes,c=>ReferenceEquals(c.Before,baseValue.Node));
        Assert.Contains(changes,c=>ReferenceEquals(c.Before,extraValue.Node));
        Assert.Equal(2,maps);
        // The application-owned mapper may itself access source.Pump;
        // the library shares its own getters and does not deduce mapper dependencies.
        Assert.Equal(2,l.Reads);
        Assert.Equal(2,r.Reads);
        var presentation=mounted.BindFieldFormatters(new Dictionary<string,CatalogFieldFormatter>
        {
            [Flow]=CatalogFieldFormatter.Ordinary<double>((v,c)=>"base:"+v.ToString(c.Culture)),
            [Id("auto:m:Flow")]=CatalogFieldFormatter.Ordinary<double>((v,c)=>"ext:"+v.ToString(c.Culture))
        });
        var projection=comparison.Project(changesOnly:false);
        var pump=Assert.Single(projection.After!.Children);
        var baseRow=Assert.Single(pump.Children,n=>n.Origin.Node.Segment is PathSegment.Member {Id:"Flow"});
        var extra=Assert.Single(pump.Children,n=>n.Origin.Node.Segment is PathSegment.Member {Id:"catalog:metrics"});
        var extraRow=Assert.Single(extra.Children,n=>n.Origin.Node.Segment is PathSegment.Member {Id:"Flow"});
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Equal("base:2",baseRow.GetDisplayValue(context,presentation));
        Assert.Equal("ext:4",extraRow.GetDisplayValue(context,presentation));
        Assert.Equal(2,maps);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Null_parent_and_invalid_placement_do_not_invoke_mapper(bool reflection)
    {
        var original=Create<CatalogMountRoot>(reflection);
        var extension=Create<CatalogMountMetrics>(reflection).MapSource<CatalogMountRoot>(
            _=>throw new InvalidOperationException("Must not map."));
        Assert.Throws<ArgumentException>(()=>original.MountGroup("unknown",Namespace,extension));
        Assert.Throws<ArgumentException>(()=>original.MountGroup(Flow,Namespace,extension));
        Assert.Throws<ArgumentException>(()=>original.MountGroup("auto:m:Rows",Namespace,extension));
        Assert.Throws<ArgumentException>(()=>original.MountGroup("auto:m:Rows/e",Namespace,extension));
        var mounted=original.MountGroup(Parent,Namespace,extension);
        Assert.Throws<ArgumentException>(()=>mounted.MountGroup(Parent,Namespace,extension));
        Assert.Throws<ArgumentException>(()=>mounted.MountGroup("auto:",Namespace,extension));
        var source=new CatalogMountRoot(null);
        var selected=mounted.Prepare(Id("auto:m:Volume"));
        var session=mounted.Open(source);
        Assert.Equal(CatalogPlan<CatalogMountRoot>.Status.NullAncestor,Assert.Single(selected.Read(session)).Status);
        Assert.Equal(1,source.Reads);
        Assert.Equal(CatalogPlan<CatalogMountRoot>.Status.NullAncestor,Assert.Single(selected.Read(session)).Status);
        Assert.Equal(1,source.Reads);
    }
}
