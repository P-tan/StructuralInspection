using System.Globalization;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4FieldComparerTests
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
    private static CatalogPlan<T> Create<T>(bool reflection, InspectionConfiguration? configuration = null)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<T>(configuration);
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptor.GetValue(null)).CreateCatalogPlan(configuration);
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
        Assert.Throws<ArgumentException>(() => plan.BindFieldComparers(
            new Dictionary<string,IInspectionEquality> { [id] = policy }));
        Assert.Same(read,Assert.Single(a.Read(before)).Node);
        var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal("B",Assert.IsType<PathSegment.Member>(change.Path.LastSegment).Id);
        Assert.Equal(1,left.Reads);Assert.Equal(1,right.Reads);
        Assert.Single(comparison.Project().Changes);
        Assert.Throws<ArgumentException>(()=>original.BindFieldComparers(new Dictionary<string,IInspectionEquality>{{id,InspectionIdentity.CreateTyped<int>()}}));
        Assert.Throws<ArgumentException>(()=>original.BindFieldComparers(new Dictionary<string,IInspectionEquality>{{"missing",policy}}));
        Assert.Equal(CatalogPlan<Model>.Status.Missing,Assert.Single(a.Read(plan.Open(new([new("X","a","b")])))).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Manifest_uses_explicit_field_policy_without_reading_the_source(bool reflection)
    {
        const string id = "auto:m:Rows/e/m:A";
        var original = Create<Model>(reflection);
        var plan = original.BindFieldComparers(new Dictionary<string,IInspectionEquality>
        {
            [id] = InspectionIdentity.CreateTyped(StringComparer.OrdinalIgnoreCase, "fold-v1"),
            ["auto:m:Rows/e/m:B"] = InspectionIdentity.CreateTyped(StringComparer.Ordinal)
        });
        var mapped = plan.MapSource<int>(_ => throw new InvalidOperationException("Unexpected mapper."));
        var manifest = mapped.CreateManifest("model", _ => new("text", false),
            _ => new("text", "key-v1", null, null));
        var field = Assert.Single(manifest.Fields, f => f.Id == id);
        Assert.Equal("fold-v1", field.Value.ComparisonId);
        Assert.Equal("key-v1", Assert.Single(field.Scopes).Key!.ComparisonId);
        Assert.All(manifest.Fields.Where(f => f.Id != id), f => Assert.Null(f.Value.ComparisonId));
        var baseline = original.CreateManifest("model", _ => new("text", false),
            _ => new("text", "key-v1", null, null));
        Assert.Equal(new CatalogManifest.Difference(CatalogManifest.DifferenceKind.ValueContract, id),
            Assert.Single(baseline.CheckCompatibility(manifest)));
        Assert.Throws<ArgumentException>(() => plan.CreateManifest("model",
            _ => new("text", false, comparisonId: "other"), _ => new("text", "key-v1", null, null)));
    }

    [GenerateInspection]
    public sealed class NameModel(string name)
    {
        internal int Reads;
        public string Name { get { Reads++; return name; } }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Logical_policy_overrides_domain_equality_without_changing_domain_comparison(bool reflection, bool domainFirst)
    {
        const string id = "auto:m:Name";
        var builder = InspectionConfiguration.CreateBuilder();
        builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase, "fold");
        var policy = InspectionIdentity.CreateTyped(StringComparer.Ordinal, "exact");
        var bindings = new Dictionary<string,IInspectionEquality> { [id] = policy };
        var plan = Create<NameModel>(reflection, builder.Build()).BindFieldComparers(bindings);
        Assert.Throws<ArgumentException>(() => plan.BindFieldComparers(bindings));
        var left = new NameModel("alice");
        var right = new NameModel("Alice");
        var before = plan.Open(left);
        var after = plan.Open(right);
        var name = plan.Prepare(id);
        var logical = plan.CompareSelected(before, after, [name]);
        var domain = plan.CompareStructure(before, after);
        Assert.Equal(0, left.Reads + right.Reads);
        if (domainFirst) Assert.False(domain.HasChanges);
        Assert.IsType<Change.Modified>(Assert.Single(logical.Changes));
        Assert.Empty(domain.Changes);
        Assert.Same(Assert.Single(name.Read(before)).Node,
            Assert.Single(Assert.IsType<InspectionNode.Group>(logical.Before).Children));
        Assert.Same(before.Root, domain.Before);
        Assert.Equal(1, left.Reads);
        Assert.Equal(1, right.Reads);
    }

    private sealed class BucketComparer : IEqualityComparer<double?>
    {
        internal int Calls;
        public bool Equals(double? x, double? y)
        {
            Calls++;
            return Math.Floor(x!.Value) == Math.Floor(y!.Value);
        }
        public int GetHashCode(double? value) => Math.Floor(value!.Value).GetHashCode();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Basic_comparer_applies_only_to_present_values_of_the_bound_variant(bool reflection)
    {
        const string id = "auto:m:Area";
        var descriptor = CatalogVariantDescriptor.Create<FieldBindingValue?,double?>(
            new("double-v1", true, ["value-v1", "text-v1"], true));
        var original = Create<FieldBindingRoot>(reflection).BindVariants(
            new Dictionary<string,CatalogVariantDescriptor> { [id] = descriptor });
        var basic = new BucketComparer();
        var other = EqualityComparer<FieldBindingValue?>.Default;
        static (bool, double?) Extract(FieldBindingValue? value) =>
            value is FieldBindingValue.Number number ? (true, number.Data) : (false, null);
        var plan = original.BindVariantComparer<FieldBindingValue?,double?>(id, Extract, basic, other, "bucket-v1");
        var selection = plan.Prepare(id);
        Comparison CompareStructure(FieldBindingValue? a, FieldBindingValue? b) =>
            plan.CompareSelected(plan.Open(new(a)), plan.Open(new(b)), [selection]);
        var equal = CompareStructure(new FieldBindingValue.Number(1.1), new FieldBindingValue.Number(1.9));
        Assert.False(equal.HasChanges);
        Assert.Empty(equal.Changes);
        Assert.Equal(equal.Before.GetHashCode(), equal.After.GetHashCode());
        Assert.True(CompareStructure(new FieldBindingValue.Number(1.1), new FieldBindingValue.Number(2)).HasChanges);
        Assert.Equal(2, basic.Calls);
        Assert.True(CompareStructure(null, new FieldBindingValue.Number(null)).HasChanges);
        Assert.False(CompareStructure(new FieldBindingValue.Number(null), new FieldBindingValue.Number(null)).HasChanges);
        Assert.True(CompareStructure(new FieldBindingValue.Number(null), new FieldBindingValue.Number(0)).HasChanges);
        Assert.True(CompareStructure(new FieldBindingValue.Number(1), new FieldBindingValue.Text("1")).HasChanges);
        Assert.False(CompareStructure(new FieldBindingValue.Text("x"), new FieldBindingValue.Text("x")).HasChanges);
        Assert.True(CompareStructure(new FieldBindingValue.Text("x"), new FieldBindingValue.Text("y")).HasChanges);
        Assert.Equal(2, basic.Calls);
        Assert.Throws<ArgumentException>(() => original.BindVariantComparer<FieldBindingValue?,string>(
            id, _ => (true, "unused"), StringComparer.Ordinal, other));
        Assert.Throws<ArgumentException>(() => plan.BindVariantComparer<FieldBindingValue?,double?>(
            id, Extract, basic, other));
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
        var manifest = plan.CreateManifest("model", _ => new("text", false),
            _ => new("string", "ordinal", null, null));
        var contract = Assert.Single(manifest.Fields, f => f.Id == id).Value;
        Assert.Equal("bucket-v1", contract.ComparisonId);
        Assert.Equal("double-v1", contract.Id);
        Assert.True(contract.StorageNullable);
        Assert.Equal(["text-v1", "value-v1"], contract.VariantContracts.ToArray());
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reports_share_logical_changes_and_keep_non_numeric_cases_out_of_numeric_formatting(bool reflection)
    {
        const string id = "auto:m:Area";
        var descriptor = CatalogVariantDescriptor.Create<FieldBindingValue?,double?>(
            new("double-v1", true, ["value-v1", "text-v1", "unavailable-v1", "error-v1"], true));
        static (bool, double?) Extract(FieldBindingValue? value) =>
            value is FieldBindingValue.Number number ? (true, number.Data) : (false, null);
        var plan = Create<FieldBindingRoot>(reflection)
            .BindVariants(new Dictionary<string,CatalogVariantDescriptor> { [id] = descriptor })
            .BindVariantComparer<FieldBindingValue?,double?>(id, Extract, EqualityComparer<double?>.Default,
                EqualityComparer<FieldBindingValue?>.Default, "exact-v1");
        int numericCalls = 0;
        var formatter = CatalogFieldFormatter.VariantValue<FieldBindingValue?,double?>(descriptor, Extract,
            (value, context) =>
            {
                numericCalls++;
                return value?.ToString("F1", context.Culture) ?? "value-null";
            },
            (value, context) => value switch
            {
                null => "storage-null",
                FieldBindingValue.Text text => text.Data,
                FieldBindingValue.Unavailable => context.UICulture.TwoLetterISOLanguageName == "ja" ? "対象外" : "N/A",
                FieldBindingValue.Error error => error.Code,
                _ => throw new InvalidOperationException("Numeric value routed to the wrong formatter.")
            });
        var settings = new RenderConfiguration
        {
            Presentation = plan.BindFieldFormatters(new Dictionary<string,CatalogFieldFormatter> { [id] = formatter })
        };
        var context = new PresentationContext(CultureInfo.GetCultureInfo("fr-FR"), CultureInfo.GetCultureInfo("ja-JP"));
        var selection = plan.Prepare(id);
        void Check(FieldBindingValue? left, FieldBindingValue? right, int numericPerOutput, string marker, bool collision)
        {
            numericCalls = 0;
            var before = new FieldBindingRoot(left);
            var after = new FieldBindingRoot(right);
            var comparison = plan.CompareSelected(plan.Open(before), plan.Open(after), [selection]);
            var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
            var view = comparison.Project();
            Assert.Equal(0, numericCalls);
            foreach (var result in new[] { view.RenderMarkdown(context, settings), view.RenderHtml(context, settings) })
            {
                Assert.Contains(marker, result);
                Assert.Equal(collision, result.Contains("表示値一致", StringComparison.Ordinal));
            }
            Assert.Equal(numericPerOutput * 2, numericCalls);
            Assert.Same(change, Assert.Single(view.Changes).Change);
            Assert.Equal(1, before.Reads);
            Assert.Equal(1, after.Reads);
        }
        Check(new FieldBindingValue.Number(1.21), new FieldBindingValue.Number(1.22), 2, "1,2", true);
        Check(new FieldBindingValue.Number(1.2), new FieldBindingValue.Text("1,2"), 1, "1,2", true);
        Check(new FieldBindingValue.Unavailable(), new FieldBindingValue.Text("対象外"), 0, "対象外", true);
        Check(new FieldBindingValue.Error("E01"), new FieldBindingValue.Text("E01"), 0, "E01", true);
        Check(new FieldBindingValue.Number(null), null, 1, "storage-null", false);
    }
}
