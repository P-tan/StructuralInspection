using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed record MappedViewInput(double Flow,double Duration, IReadOnlyList<MappedViewRow> Rows);
public sealed record MappedViewRow([property:InspectionKey]string Id,double Area);

[GenerateInspection]
public sealed class MappedViewModel(MappedViewInput source)
{
    internal int Reads;
    public double Volume {get {Reads++;return source.Flow*source.Duration;}}
    public IReadOnlyList<MappedViewRow> Peaks=>source.Rows;
    public FieldBindingValue? Result=>new FieldBindingValue.Number(source.Flow);
    public double Unselected=>throw new InvalidOperationException("Unselected getter.");
}

public sealed class V4CatalogIndependentViewTests
{
    private static CatalogPlan<MappedViewModel> Create(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<MappedViewModel>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<MappedViewModel>));
        return Assert.IsType<GeneratedSchema<MappedViewModel>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mapped_view_reuses_one_evaluation_for_reads_comparison_and_projection(bool reflection)
    {
        int maps=0;
        var views=new List<MappedViewModel>();
        var original=Create(reflection);
        var mapped=original.MapSource<MappedViewInput>(source=>
        {
            maps++;
            var view=new MappedViewModel(source);
            views.Add(view);
            return view;
        });
        Assert.Equal(original.Fields.Select(f=>f.Id),mapped.Fields.Select(f=>f.Id));
        Assert.Equal(0,maps);
        var volume=mapped.Prepare("auto:m:Volume");
        var area=mapped.Prepare("auto:m:Peaks/e/m:Area",
            new CatalogPlan<MappedViewInput>.Binding.ByKey("auto:m:Peaks",typeof(string),"x"));
        var before=mapped.Open(new(2,3,[new("x",1),new("y",2)]));
        var after=mapped.Open(new(3,2,[new("x",10),new("y",2)]));
        var comparison=mapped.CompareSelected(before,after,[volume,area]);
        Assert.Equal(0,maps);
        var value=Assert.Single(volume.Read(before));
        Assert.Equal(6d,Assert.IsType<InspectionNode.Scalar>(value.Node).Value);
        Assert.Equal(1,maps);
        Assert.Equal(1,views[0].Reads);
        var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal(2,maps);
        Assert.Same(Assert.Single(area.Read(after)).Node,change.After);
        Assert.Same(value.Node,Assert.Single(volume.Read(before)).Node);
        Assert.True(comparison.HasChanges);
        Assert.Single(comparison.Project().Changes);
        Assert.Equal(2,maps);
        Assert.All(views,v=>Assert.Equal(1,v.Reads));
        Assert.Throws<ArgumentException>(()=>volume.Read(mapped.MapSource<MappedViewInput>(x=>x)
            .Open(new(1,1,[]))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mapped_view_preserves_static_contracts_and_scope_without_invoking_mapper(bool reflection)
    {
        var descriptor=CatalogVariantDescriptor.Create<FieldBindingValue?,double?>(
            new("double-v1",true,["value-v1","text-v1"],storageNullable:true));
        var original=Create(reflection).BindVariants(
            new Dictionary<string,CatalogVariantDescriptor>{{"auto:m:Result",descriptor}});
        var mapped=original.MapSource<MappedViewInput>(_=>throw new InvalidOperationException("Must not map."));
        var field=Assert.Single(mapped.Fields,f=>f.Id=="auto:m:Result");
        Assert.Equal(typeof(double?),field.BasicType);
        Assert.Same(descriptor,field.Variant);
        var manifest=mapped.CreateManifest("view",f=>new(f.Type.Name,false),
            _=>new("string","ordinal",null,null));
        Assert.Equal(descriptor.Contract,Assert.Single(manifest.Fields,f=>f.Id==field.Id).Value);
        var repeated=Assert.Single(manifest.Fields,f=>f.Id=="auto:m:Peaks/e/m:Area");
        Assert.Equal("auto:m:Peaks",Assert.Single(repeated.Scopes).Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mapper_null_and_exception_are_not_converted_to_field_variants(bool reflection)
    {
        var original=Create(reflection);
        var nullView=original.MapSource<MappedViewInput>(_=>null!);
        Assert.Equal(CatalogPlan<MappedViewInput>.Status.NullAncestor,
            Assert.Single(nullView.Prepare("auto:m:Volume").Read(nullView.Open(new(1,1,[])))).Status);
        int attempts=0;
        var failure=new InvalidOperationException("mapping failed");
        var failing=original.MapSource<MappedViewInput>(_=>{attempts++;throw failure;});
        var session=failing.Open(new(1,1,[]));
        var field=failing.Prepare("auto:m:Volume");
        Assert.Equal(0,attempts);
        Assert.Same(failure,Assert.Throws<InvalidOperationException>(()=>field.Read(session).ToArray()));
        Assert.Same(failure,Assert.Throws<InvalidOperationException>(()=>field.Read(session).ToArray()));
        Assert.Equal(1,attempts);
    }
}
