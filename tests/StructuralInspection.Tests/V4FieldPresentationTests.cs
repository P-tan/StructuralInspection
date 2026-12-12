using System.Globalization;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record FieldPresentationRoot(IReadOnlyList<FieldPresentationRow> Rows,
    IReadOnlyDictionary<string,double> Values);
public sealed record FieldPresentationRow([property:InspectionKey] string Id,
    FieldBindingValue? Area,FieldBindingValue? Comment,double Ordinary);

public sealed class V4FieldPresentationTests
{
    private const string Rows="auto:m:Rows";
    private const string Area=Rows+"/e/m:Area";
    private const string Comment=Rows+"/e/m:Comment";
    private const string Ordinary=Rows+"/e/m:Ordinary";
    private static CatalogPlan<FieldPresentationRoot> Create(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<FieldPresentationRoot>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<FieldPresentationRoot>));
        return Assert.IsType<GeneratedSchema<FieldPresentationRoot>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }
    private static CatalogVariantDescriptor Number()
        =>CatalogVariantDescriptor.Create<FieldBindingValue?,double?>(new("double-v1",true,
            ["value-v1","text-v1"],storageNullable:true));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Field_formatter_reuses_value_and_change_display_with_independent_cultures(bool reflection)
    {
        var number=Number();
        var catalog=Create(reflection).BindVariants(new Dictionary<string,CatalogVariantDescriptor>
            {{Area,number},{Comment,number}});
        int basicCalls=0,otherCalls=0,extractCalls=0;
        var formatter=CatalogFieldFormatter.VariantValue<FieldBindingValue?,double?>(number,
            value=>{extractCalls++;return value is FieldBindingValue.Number n?(true,n.Data):(false,null);},
            (value,context)=>{basicCalls++;return value?.ToString("F2",context.Culture)??"value-null";},
            (value,context)=>{otherCalls++;return value is FieldBindingValue.Text t?t.Data:
                "storage-null-"+context.UICulture.TwoLetterISOLanguageName;});
        var defaults=PresentationConfiguration.CreateBuilder();
        defaults.For<FieldBindingValue?>().Formatter((_,_)=>"storage-default");
        defaults.For<double>().Formatter((_,_)=>"ordinary-default");
        var registration=new Dictionary<string,CatalogFieldFormatter>{{Area,formatter},
            {Ordinary,CatalogFieldFormatter.Ordinary<double>((_,_)=>null)}};
        var configuration=catalog.BindFieldFormatters(registration,defaults.Build());
        registration.Clear();
        var culture=CultureInfo.GetCultureInfo("de-DE");
        var uiCulture=CultureInfo.GetCultureInfo("ja-JP");
        var context=new PresentationContext(culture,uiCulture);
        var left=catalog.Open(new([new("a",new FieldBindingValue.Number(1.234),new FieldBindingValue.Number(1),2),
            new("b",new FieldBindingValue.Number(null),null,3)],new Dictionary<string,double>()));
        var right=catalog.Open(new([new("a",new FieldBindingValue.Text("1,23"),new FieldBindingValue.Number(2),2),
            new("b",null,null,3)],new Dictionary<string,double>()));
        var area=catalog.Prepare(Area,new CatalogPlan<FieldPresentationRoot>.Binding.All(Rows));
        var comparison=catalog.CompareStructure(left,right);
        var projected=comparison.Project(changesOnly:false);
        var rows=Assert.Single(projected.After!.Children,r=>r.Origin.Node.Segment is PathSegment.Member {Id:"Rows"});
        var rowA=Assert.Single(rows.Children,r=>r.Origin.Node.Segment is PathSegment.Key {Value:"a"});
        var rowB=Assert.Single(rows.Children,r=>r.Origin.Node.Segment is PathSegment.Key {Value:"b"});
        ProjectedNode Field(ProjectedNode row,string name)=>Assert.Single(row.Children,
            r=>r.Origin.Node.Segment is PathSegment.Member member&&member.Id==name);
        Assert.Equal(0,basicCalls+otherCalls+extractCalls);
        var a=Field(rowA,"Area");
        Assert.Equal("1,23",a.GetDisplayValue(context,configuration));
        var change=a.GetChangeDisplay(context,configuration)!;
        Assert.Equal("1,23",change.Before);
        Assert.Equal("1,23",change.After);
        Assert.True(change.HasDisplayCollision);
        var b=Field(rowB,"Area");
        var nullChange=b.GetChangeDisplay(context,configuration)!;
        Assert.Equal("value-null",nullChange.Before);
        Assert.Equal("storage-null-ja",nullChange.After);
        Assert.Equal("storage-default",Field(rowA,"Comment").GetDisplayValue(context,configuration));
        Assert.Equal("ordinary-default",Field(rowA,"Ordinary").GetDisplayValue(context,configuration));
        Assert.Equal(2,basicCalls);
        Assert.Equal(3,otherCalls);
        Assert.Equal(4,extractCalls);
        var direct=Assert.Single(area.Read(right),r=>ReferenceEquals(r.Node,a.Origin.Node));
        Assert.Equal("1,23",ProjectionPresentation.ValueAt(Assert.IsType<InspectionNode.Scalar>(direct.Node),
            new(direct.Node!,direct.Path,null),context,configuration.Rules));
        Assert.Equal(3,comparison.Changes.Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Formatter_contracts_are_validated_before_evaluation(bool reflection)
    {
        var catalog=Create(reflection);
        var format=CatalogFieldFormatter.Ordinary<double>((_,_)=>throw new InvalidOperationException());
        Assert.Throws<ArgumentException>(()=>catalog.BindFieldFormatters(
            new Dictionary<string,CatalogFieldFormatter>{{"unknown",format}}));
        Assert.Throws<ArgumentException>(()=>catalog.BindFieldFormatters(
            new Dictionary<string,CatalogFieldFormatter>{{Area,format}}));
        Assert.Throws<ArgumentException>(()=>catalog.BindFieldFormatters(
            new Dictionary<string,CatalogFieldFormatter>{{"auto:m:Values/k",CatalogFieldFormatter.Ordinary<string>((_,_)=>null)}}));
        var bound=catalog.BindFieldFormatters(new Dictionary<string,CatalogFieldFormatter>{{Ordinary,format}});
        Assert.Throws<ArgumentException>(()=>catalog.BindFieldFormatters(
            new Dictionary<string,CatalogFieldFormatter>{{Ordinary,format}},bound));
        var number=Number();
        Assert.Throws<ArgumentException>(()=>CatalogFieldFormatter.VariantValue<FieldBindingValue?,string>(
            number,_=>(false,""),(v,_)=>v,(_,_)=>null));
    }

    [Fact]
    public void Variant_basic_fallback_is_basic_value_and_does_not_format_storage()
    {
        var format=CatalogFieldFormatter.VariantValue<FieldBindingValue?,double?>(Number(),
            value=>value is FieldBindingValue.Number n?(true,n.Data):(false,null),
            (_,_)=>null,(_,_)=>throw new InvalidOperationException());
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        Assert.Equal("1.25",format.Format(new FieldBindingValue.Number(1.25),context));
    }
}
