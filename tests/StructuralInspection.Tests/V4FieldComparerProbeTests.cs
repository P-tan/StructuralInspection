using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4FieldComparerProbeTests
{
    [GenerateInspection]
    public sealed record Model(IReadOnlyList<Row> Rows);
    public sealed class Row(string id,string a,string b)
    {
        internal int Reads;
        [InspectionKey] public string Id=>id;
        public string A {get {Reads++;return a;}}
        public string B=>b;
        public double Other=>throw new InvalidOperationException("Unselected getter.");
    }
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
    public void Field_specific_value_policy_preserves_key_matching_lazy_values_and_other_fields(bool reflection)
    {
        var original=Create<Model>(reflection);
        const string id="auto:m:Rows/e/m:A";
        var policy=InspectionIdentity.CreateTyped(StringComparer.OrdinalIgnoreCase);
        var rules=new Dictionary<string,IInspectionEquality>{{id,policy}};
        var plan=original.BindFieldComparers(rules);
        rules.Clear();
        var binding=new CatalogPlan<Model>.Binding.ByKey("auto:m:Rows",typeof(string),"x");
        var a=plan.Prepare(id,binding);
        var b=plan.Prepare("auto:m:Rows/e/m:B",binding);
        var left=new Row("x","abc","abc");
        var right=new Row("x","ABC","ABC");
        var before=plan.Open(new([left]));
        var after=plan.Open(new([right]));
        var comparison=plan.CompareSelected(before,after,[a,b]);
        Assert.Equal(0,left.Reads+right.Reads);
        var read=Assert.IsType<InspectionNode.Scalar>(Assert.Single(a.Read(before)).Node);
        Assert.Same(policy,read.Policy);
        Assert.Same(read,Assert.Single(a.Read(before)).Node);
        var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal("B",Assert.IsType<PathSegment.Member>(change.Path.LastSegment).Id);
        Assert.Equal(1,left.Reads);Assert.Equal(1,right.Reads);
        Assert.Single(comparison.Project().Changes);
        Assert.Throws<ArgumentException>(()=>original.BindFieldComparers(new Dictionary<string,IInspectionEquality>{{id,InspectionIdentity.CreateTyped<int>()}}));
        Assert.Throws<ArgumentException>(()=>original.BindFieldComparers(new Dictionary<string,IInspectionEquality>{{"missing",policy}}));
        Assert.Equal(CatalogPlan<Model>.Status.Missing,Assert.Single(a.Read(plan.Open(new([new("X","a","b")])))).Status);
    }

    private sealed class VariantComparer : IEqualityComparer<FieldBindingValue>
    {
        public bool Equals(FieldBindingValue? x,FieldBindingValue? y)
            =>(x,y) switch
            {
                (FieldBindingValue.Number a,FieldBindingValue.Number b)=>Bucket(a.Data)==Bucket(b.Data),
                _=>object.Equals(x,y)
            };
        private static double? Bucket(double? value)=>value is double v?Math.Floor(v):null;
        public int GetHashCode(FieldBindingValue value)=>value is FieldBindingValue.Number n
            ?HashCode.Combine(1,Bucket(n.Data)):value.GetHashCode();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Variant_storage_comparer_keeps_null_and_non_numeric_cases_distinct(bool reflection)
    {
        const string id="auto:m:Area";
        var original=Create<FieldBindingRoot>(reflection);
        var plan=original.BindVariants(new Dictionary<string,CatalogVariantDescriptor>{{id,
            CatalogVariantDescriptor.Create<FieldBindingValue?,double?>(new("double-v1",true,["value-v1","text-v1"],true))}})
            .BindFieldComparers(new Dictionary<string,IInspectionEquality>{{id,InspectionIdentity.CreateTyped(new VariantComparer(),"bucket-v1")}});
        var selection=plan.Prepare(id);
        bool Changed(FieldBindingValue? a,FieldBindingValue? b)=>plan.CompareSelected(plan.Open(new(a)),plan.Open(new(b)),[selection]).HasChanges;
        Assert.False(Changed(new FieldBindingValue.Number(1.1),new FieldBindingValue.Number(1.9)));
        Assert.True(Changed(new FieldBindingValue.Number(1.1),new FieldBindingValue.Number(2)));
        Assert.True(Changed(new FieldBindingValue.Number(1.1),new FieldBindingValue.Text("1")));
        Assert.True(Changed(null,new FieldBindingValue.Number(null)));
        Assert.False(Changed(new FieldBindingValue.Text("x"),new FieldBindingValue.Text("x")));
        Assert.True(Changed(new FieldBindingValue.Text("x"),new FieldBindingValue.Text("y")));
        Assert.Throws<ArgumentException>(()=>plan.BindFieldComparers(new Dictionary<string,IInspectionEquality>{{id,InspectionIdentity.CreateTyped<double?>()}}));
    }
}
