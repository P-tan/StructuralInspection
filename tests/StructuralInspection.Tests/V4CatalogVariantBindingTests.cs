using System.Globalization;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

// An application-owned union, rather than a library-defined public type.
[InspectionAtomic]
public abstract record BindingProbeValue
{
    private BindingProbeValue() { }
    public sealed record Number(double Data):BindingProbeValue;
    public sealed record Text(string Data):BindingProbeValue;
    public sealed record Unavailable(string Code):BindingProbeValue;
    public sealed record Error(string Code,string? Detail):BindingProbeValue;
}

[GenerateInspection]
public sealed class BindingProbeRoot(BindingProbeValue? value)
{
    internal int Reads;
    public BindingProbeValue? Result { get { Reads++; return value; } }
    public double Ordinary=>throw new InvalidOperationException("Unselected getter.");
}

public sealed class V4CatalogVariantBindingTests
{
    private static CatalogVariantAdapter<BindingProbeValue?,double> Adapter()
        =>new(new("double-v1",true,["value-v1","text-ordinal-v1","unavailable-v1","error-v1"]),
            value=>value is BindingProbeValue.Number n?(true,n.Data):(false,default));

    private static CatalogPlan<BindingProbeRoot> Catalog(bool reflection,CatalogVariantDescriptor descriptor)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<BindingProbeRoot>(variants:[descriptor]);
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var field=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<BindingProbeRoot>));
        return Assert.IsType<GeneratedSchema<BindingProbeRoot>>(field.GetValue(null)).CreateCatalogPlan(variants:[descriptor]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Explicit_domain_adapter_connects_static_metadata_and_manifest_without_reading_values(bool reflection)
    {
        var adapter=Adapter();
        var catalog=Catalog(reflection,adapter.Descriptor);
        var variant=Assert.Single(catalog.Fields,f=>f.Id=="auto:m:Result");
        Assert.Equal(typeof(BindingProbeValue),variant.Type);
        Assert.Equal(typeof(double),variant.BasicType);
        Assert.True(variant.IsNumeric);
        Assert.Same(adapter.Descriptor,variant.Variant);
        var ordinary=Assert.Single(catalog.Fields,f=>f.Id=="auto:m:Ordinary");
        Assert.Equal(typeof(double),ordinary.Type);
        Assert.Equal(ordinary.Type,ordinary.BasicType);
        Assert.True(ordinary.IsNumeric);
        Assert.Null(ordinary.Variant);
        var manifest=catalog.CreateManifest("report-v1",f=>
        {
            Assert.Equal(ordinary.Id,f.Id);
            return new("double-v1",false);
        },_=>throw new InvalidOperationException("No key scopes."));
        Assert.Equal(adapter.Descriptor.Contract,Assert.Single(manifest.Fields,f=>f.Id==variant.Id).Value);
        Assert.Equal(new CatalogValueContract("double-v1",false),
            Assert.Single(manifest.Fields,f=>f.Id==ordinary.Id).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Typed_basic_formatter_reuses_the_existing_presentation_pipeline(bool reflection)
    {
        var adapter=Adapter();
        var catalog=Catalog(reflection,adapter.Descriptor);
        var selected=catalog.Prepare("auto:m:Result");
        var values=new BindingProbeValue?[]
        {
            new BindingProbeValue.Number(1.231),
            new BindingProbeValue.Number(1.232),
            new BindingProbeValue.Text("1.23"),
            new BindingProbeValue.Unavailable("N/A"),
            new BindingProbeValue.Error("Failure","1.23"),
            null
        };
        var culture=CultureInfo.InvariantCulture;
        int calls=0;
        var builder=PresentationOptions.CreateBuilder();
        builder.For<BindingProbeValue?>().Formatter(adapter.BindFormatter((number,c)=>
        {
            calls++;
            return number.ToString("F2",c);
        },(value,_)=>value switch
        {
            BindingProbeValue.Text text=>text.Data,
            BindingProbeValue.Unavailable unavailable=>unavailable.Code,
            BindingProbeValue.Error error=>error.Detail??error.Code,
            null=>"(null)",
            _=>throw new InvalidOperationException("Unexpected variant.")
        }));
        var options=builder.Build();
        var context=PresentationContext.ForCulture(culture);

        foreach(var before in values)
        foreach(var after in values)
        {
            var a=new BindingProbeRoot(before);
            var b=new BindingProbeRoot(after);
            var left=catalog.Open(a);
            var right=catalog.Open(b);
            var comparison=catalog.CompareSelected(left,right,[selected]);
            Assert.Equal(0,a.Reads+b.Reads);
            Assert.Equal(!Equals(before,after),comparison.HasChanges);
            var l=Assert.Single(selected.Read(left));
            var r=Assert.Single(selected.Read(right));
            Assert.Equal(CatalogPlan<BindingProbeRoot>.Status.Present,r.Status);
            Assert.Equal(after,Assert.IsType<InspectionNode.Scalar>(r.Node).Value);
            if(comparison.HasChanges)
            {
                var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
                Assert.Same(l.Node,change.Before);
                Assert.Same(r.Node,change.After);
                var row=Assert.Single(comparison.Project(changesOnly:false).After!.Children);
                calls=0;
                var display=row.GetChangeDisplay(context,options)!;
                Assert.Equal((before is BindingProbeValue.Number?1:0)+(after is BindingProbeValue.Number?1:0),calls);
                Assert.Equal(display.Before==display.After,display.HasDisplayCollision);
            }
            Assert.Equal(1,a.Reads);
            Assert.Equal(1,b.Reads);
        }
        Assert.Equal(CatalogPlan<BindingProbeRoot>.Status.NullAncestor,
            Assert.Single(selected.Read(catalog.Open(null!))).Status);
        Assert.Throws<InvalidOperationException>(()=>catalog.Prepare("auto:m:Ordinary").Read(catalog.Open(new(null))).ToArray());
    }

    [Fact]
    public void Null_basic_formatter_result_falls_back_to_basic_value_not_wrapper()
    {
        var adapter=Adapter();
        var format=adapter.BindFormatter((_,_)=>null,(_,_)=>throw new InvalidOperationException());
        Assert.Equal("1.25",format(new BindingProbeValue.Number(1.25),CultureInfo.InvariantCulture));
    }
}
