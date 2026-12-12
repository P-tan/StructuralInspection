using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[InspectionAtomic]
public abstract record FieldBindingValue
{
    private FieldBindingValue() { }
    public sealed record Number(double? Data):FieldBindingValue;
    public sealed record Text(string Data):FieldBindingValue;
    public sealed record Unavailable : FieldBindingValue;
    public sealed record Error(string Code) : FieldBindingValue;
}

[GenerateInspection]
public sealed class FieldBindingRoot(FieldBindingValue? area)
{
    internal int Reads;
    public FieldBindingValue? Area { get { Reads++; return area; } }
    public FieldBindingValue? Comment=>throw new InvalidOperationException("Unselected getter.");
    public double Ordinary=>throw new InvalidOperationException("Unselected getter.");
    public IReadOnlyDictionary<string,int> Map=>throw new InvalidOperationException("Unselected getter.");
}

public sealed class V4FieldVariantBindingTests
{
    private const string Area="auto:m:Area";
    private const string Comment="auto:m:Comment";
    private static CatalogPlan<FieldBindingRoot> Create(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<FieldBindingRoot>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<FieldBindingRoot>));
        return Assert.IsType<GeneratedSchema<FieldBindingRoot>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    private static CatalogVariantDescriptor Number()
        =>CatalogVariantDescriptor.Create<FieldBindingValue?,double?>(new("double-v1",true,
            ["value-v1","text-v1"],storageNullable:true));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Same_storage_type_can_have_distinct_basic_types_by_field_identity(bool reflection)
    {
        var original=Create(reflection);
        var number=Number();
        var text=CatalogVariantDescriptor.Create<FieldBindingValue?,string>(new("string-v1",false,
            ["value-v1","text-v1"],storageNullable:true));
        var definitions=new Dictionary<string,CatalogVariantDescriptor>(StringComparer.Ordinal)
        {
            [Area]=number,[Comment]=text
        };
        var bound=original.BindVariants(definitions);
        definitions.Clear();
        var area=Assert.Single(bound.Fields,x=>x.Id==Area);
        var comment=Assert.Single(bound.Fields,x=>x.Id==Comment);
        Assert.Equal(typeof(FieldBindingValue),area.Type);
        Assert.Equal(area.Type,comment.Type);
        Assert.Equal(typeof(double?),area.BasicType);
        Assert.Equal(typeof(string),comment.BasicType);
        Assert.True(area.IsNumeric);
        Assert.False(comment.IsNumeric);
        Assert.Same(number,area.Variant);
        Assert.Same(text,comment.Variant);
        Assert.Null(Assert.Single(original.Fields,x=>x.Id==Area).Variant);
        var ordinary=Assert.Single(bound.Fields,x=>x.Id=="auto:m:Ordinary");
        Assert.Equal(typeof(double),ordinary.BasicType);
        Assert.True(ordinary.IsNumeric);
        int ordinaryContracts=0;
        var manifest=bound.CreateManifest("report",field=>
        {
            Assert.Null(field.Variant);
            ordinaryContracts++;
            return new(field.Type==typeof(double)?"double-v1":"other-v1",false);
        },_=>new("string","ordinal",null,null));
        Assert.Equal(3,ordinaryContracts);
        Assert.Equal(number.Contract,Assert.Single(manifest.Fields,x=>x.Id==Area).Value);
        Assert.Equal(text.Contract,Assert.Single(manifest.Fields,x=>x.Id==Comment).Value);
        Assert.Same(bound,bound.BindVariants(new Dictionary<string,CatalogVariantDescriptor>()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bound_metadata_keeps_existing_scalar_and_cache_semantics(bool reflection)
    {
        var original=Create(reflection);
        var bound=original.BindVariants(new Dictionary<string,CatalogVariantDescriptor>{{Area,Number()}});
        var left=new FieldBindingRoot(null);
        var right=new FieldBindingRoot(new FieldBindingValue.Number(null));
        var before=bound.Open(left);
        var after=bound.Open(right);
        var selected=bound.Prepare(Area);
        var comparison=bound.CompareSelected(before,after,[selected]);
        Assert.Equal(0,left.Reads+right.Reads);
        var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        var l=Assert.Single(selected.Read(before));
        var r=Assert.Single(selected.Read(after));
        Assert.Equal(CatalogPlan<FieldBindingRoot>.Status.Present,l.Status);
        Assert.Equal(CatalogPlan<FieldBindingRoot>.Status.Present,r.Status);
        Assert.Null(Assert.IsType<InspectionNode.Scalar>(l.Node).Value);
        Assert.IsType<FieldBindingValue.Number>(Assert.IsType<InspectionNode.Scalar>(r.Node).Value);
        Assert.Same(l.Node,change.Before);
        Assert.Same(r.Node,change.After);
        Assert.Equal(1,left.Reads);
        Assert.Equal(1,right.Reads);
        Assert.Throws<ArgumentException>(()=>selected.Read(original.Open(right)));
        Assert.Equal(CatalogPlan<FieldBindingRoot>.Status.NullAncestor,
            Assert.Single(selected.Read(bound.Open(null!))).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Invalid_bindings_fail_before_evaluation_and_do_not_mutate_source_plan(bool reflection)
    {
        var original=Create(reflection);
        var number=Number();
        Assert.Throws<ArgumentException>(()=>original.BindVariants(
            new Dictionary<string,CatalogVariantDescriptor>{{"unknown",number}}));
        Assert.Throws<ArgumentException>(()=>original.BindVariants(
            new Dictionary<string,CatalogVariantDescriptor>{{"auto:m:Ordinary",number}}));
        Assert.Throws<ArgumentException>(()=>original.BindVariants(
            new Dictionary<string,CatalogVariantDescriptor>{{"auto:m:Map/k",
                CatalogVariantDescriptor.Create<string,string>(new("string-v1",false))}}));
        var valid=new Dictionary<string,CatalogVariantDescriptor>{{Area,number}};
        var bound=original.BindVariants(valid);
        Assert.Throws<ArgumentException>(()=>bound.BindVariants(valid));
        Assert.All(original.Fields,f=>Assert.Null(f.Variant));
    }

    [Fact]
    public void Nullability_cannot_promise_null_for_nonnullable_value_types()
    {
        Assert.Throws<ArgumentException>(()=>CatalogVariantDescriptor.Create<string,double>(
            new("double-v1",true,storageNullable:false)));
        Assert.Throws<ArgumentException>(()=>CatalogVariantDescriptor.Create<int,double>(
            new("double-v1",false,storageNullable:true)));
        var valid=CatalogVariantDescriptor.Create<int?,double?>(new("double-v1",true,storageNullable:true));
        Assert.NotNull(valid.Contract);
        Assert.True(valid.Contract.Nullable);
        Assert.True(valid.Contract.StorageNullable);
    }
}
