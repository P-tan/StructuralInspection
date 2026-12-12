using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CatalogPlanRoot
{
    public required IReadOnlyDictionary<string,CatalogPlanBucket> Buckets { get; init; }
    public required IReadOnlyList<CatalogPlanRow> Rows { get; init; }
    public int Unselected=>throw new InvalidOperationException("Unselected getter.");
}
public sealed record CatalogPlanBucket(IReadOnlyList<CatalogPlanRow> Rows);
public sealed class CatalogPlanRow(string id,int area)
{
    [InspectionKey]
    public string Id { get { Interlocked.Increment(ref CatalogPlanCounts.Keys); return id; } }
    public int Area { get { Interlocked.Increment(ref CatalogPlanCounts.Areas); return area; } }
    public int Other { get { Interlocked.Increment(ref CatalogPlanCounts.Other); return 0; } }
}
internal static class CatalogPlanCounts
{
    internal static int Keys,Areas,Other;
    internal static void Reset(){Keys=0;Areas=0;Other=0;}
}

public sealed class V4CatalogPlanTests
{
    private static GeneratedSchema<CatalogPlanRoot> Schema()
    {
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<CatalogPlanRoot>));
        return Assert.IsType<GeneratedSchema<CatalogPlanRoot>>(descriptor.GetValue(null));
    }

    private static CatalogPlan<CatalogPlanRoot> Create(bool reflection,InspectionConfiguration? options=null)
        => reflection?ReflectionInspection.CreateCatalogPlan<CatalogPlanRoot>(options):Schema().CreateCatalogPlan(options);

    private static CatalogPlanRoot Root(int area)=>new()
    {
        Buckets=new Dictionary<string,CatalogPlanBucket>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"]=new([new("x",area),new("y",2)]),
            ["B"]=new([new("x",99)])
        },
        Rows=[new("x",area),new("y",2)]
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_keys_keep_the_request_ordinal_even_when_their_paths_match(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var catalog = Create(reflection);
        const string scope = "auto:m:Buckets";
        CatalogPlan<CatalogPlanRoot>.PreparedSelection Key(string key)
            => catalog.Prepare(scope + "/k", new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(scope, typeof(string), key));
        var batch = new CatalogPlan<CatalogPlanRoot>.PreparedBatch(catalog, [Key("z"), Key("a"), Key("q")]);
        var input = catalog.Open(Root(2));
        var values = batch.Read(input).ToArray();
        Assert.Equal(new[] { 0, 1, 2 }, values.Select(v => v.SelectionIndex));
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Missing, values[0].Result.Status);
        Assert.Equal(values[0].Result, values[2].Result);
        Assert.True(values[1].Result.IsMapKey);
        Assert.Equal("A", Assert.IsType<InspectionNode.Scalar>(values[1].Result.Node).Value);
        Assert.False(batch.CompareStructure(input, input).HasChanges);
        Assert.Equal(0, CatalogPlanCounts.Areas + CatalogPlanCounts.Keys + CatalogPlanCounts.Other);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Prepared_batch_snapshots_selections_and_reuses_only_the_supplied_sessions(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var catalog = Create(reflection);
        const string scope = "auto:m:Rows";
        const string field = scope + "/e/m:Area";
        var first = catalog.Prepare(field, new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(scope, typeof(string), "x"));
        var other = catalog.Prepare(field, new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(scope, typeof(string), "y"));
        var selections = new[] { other, first };
        var batch = new CatalogPlan<CatalogPlanRoot>.PreparedBatch(catalog, selections);
        selections[1] = other;
        Assert.Throws<ArgumentException>(() => new CatalogPlan<CatalogPlanRoot>.PreparedBatch(catalog, selections));
        var before = catalog.Open(Root(5));
        var after = catalog.Open(Root(7));
        var values = batch.Read(before);
        var comparison = batch.CompareStructure(before, after);
        Assert.Equal(0, CatalogPlanCounts.Areas + CatalogPlanCounts.Keys + CatalogPlanCounts.Other);
        Assert.Equal(new[] { 2, 5 }, values.Select(v => (int)Assert.IsType<InspectionNode.Scalar>(v.Result.Node).Value!));
        var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Same(change.Before, values.Last().Result.Node);
        Assert.Same(change.After, batch.Read(after).Last().Result.Node);
        Assert.Equal(new[] { 0, 1 }, values.Select(v => v.SelectionIndex));
        Assert.Equal(4, CatalogPlanCounts.Areas);
        Assert.Equal(0, CatalogPlanCounts.Other);
        Assert.Equal(9, Assert.IsType<InspectionNode.Scalar>(batch.Read(catalog.Open(Root(9))).Last().Result.Node).Value);
        Assert.Throws<ArgumentException>(() => batch.Read(Create(reflection).Open(Root(7))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_selection_reuses_the_exact_bound_lazy_plan_and_domain_comparison(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<CatalogPlanRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var catalog=Create(reflection,builder.Build());
        const string outer="auto:m:Buckets";
        const string inner=outer+"/e/m:Rows";
        const string field=inner+"/e/m:Area";
        var selected=catalog.Prepare(field,
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(outer,typeof(string),"a"),
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(inner,typeof(string),"X"));
        var left=catalog.Open(Root(1));
        var right=catalog.Open(Root(10));
        var comparison=catalog.CompareStructure(left,right);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
        var old=Assert.Single(selected.Read(left));
        var current=Assert.Single(selected.Read(right));
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Present,current.Status);
        Assert.Equal(10,Assert.IsType<InspectionNode.Scalar>(current.Node).Value);
        Assert.Equal(4,CatalogPlanCounts.Keys);
        Assert.Equal(2,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Other);
        Assert.Same(current.Node,Assert.Single(selected.Read(right)).Node);
        Assert.Same(left.Root,comparison.Before);
        Assert.Same(right.Root,comparison.After);
        var change=Assert.IsType<Change.Modified>(comparison.Changes.First());
        Assert.Same(old.Node,change.Before);
        Assert.Same(current.Node,change.After);
        Assert.Equal(current.Path,change.Path);
        Assert.Equal(2,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Other);
        var other=Create(reflection,builder.Build());
        Assert.Throws<ArgumentException>(()=>selected.Read(other.Open(Root(9))));
        Assert.Throws<ArgumentException>(()=>catalog.CompareStructure(left,other.Open(Root(9))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_null_and_map_key_are_distinct_without_evaluating_payload(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var catalog=Create(reflection);
        const string outer="auto:m:Buckets";
        const string inner=outer+"/e/m:Rows";
        var input=catalog.Open(Root(1));
        var key=catalog.Prepare(outer+"/k",new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(outer,typeof(string),"a"));
        var result=Assert.Single(key.Read(input));
        Assert.True(result.IsMapKey);
        Assert.Equal("A",Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
        var missing=catalog.Prepare(inner+"/e/m:Area",
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(outer,typeof(string),"unknown"),
            new CatalogPlan<CatalogPlanRoot>.Binding.All(inner));
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Missing,Assert.Single(missing.Read(input)).Status);
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.NullAncestor,Assert.Single(key.Read(catalog.Open(null!))).Status);
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(inner+"/e/m:Area",
            new CatalogPlan<CatalogPlanRoot>.Binding.All(inner),
            new CatalogPlan<CatalogPlanRoot>.Binding.All(outer)));
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Effective_configuration_controls_fields_and_scope_before_values_are_read(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<CatalogPlanRow>().Positional();
        builder.For<CatalogPlanRow>().Member(x=>x.Other).Ignore();
        var catalog=Create(reflection,builder.Build());
        const string scope="auto:m:Rows";
        const string field=scope+"/e/m:Area";
        Assert.Contains(catalog.Fields,x=>x.Id==field && x.Type==typeof(int));
        Assert.DoesNotContain(catalog.Fields,x=>x.Id==scope+"/e/m:Other");
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(scope+"/e/m:Other",
            new CatalogPlan<CatalogPlanRoot>.Binding.All(scope)));
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(field,
            new CatalogPlan<CatalogPlanRoot>.Binding.ByKey(scope,typeof(string),"x")));
        Assert.Throws<ArgumentException>(()=>catalog.Prepare(field,
            new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,-1)));
        var selection=catalog.Prepare(field,new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,1));
        var missing=catalog.Prepare(field,new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,9));
        var session=catalog.Open(Root(1));
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
        Assert.Equal(CatalogPlan<CatalogPlanRoot>.Status.Missing,Assert.Single(missing.Read(session)).Status);
        Assert.Equal(0,CatalogPlanCounts.Areas);
        var result=Assert.Single(selection.Read(session));
        Assert.Equal(2,Assert.IsType<InspectionNode.Scalar>(result.Node).Value);
        Assert.Equal(1,Assert.IsType<PathSegment.Index>(result.Path.ElementAt(1)).Position);
        Assert.Equal(1,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Other);
        var empty=catalog.Open(new CatalogPlanRoot
        {
            Buckets=new Dictionary<string,CatalogPlanBucket>(), Rows=[]
        });
        Assert.Empty(catalog.Prepare(field,new CatalogPlan<CatalogPlanRoot>.Binding.All(scope)).Read(empty));
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Selected_comparison_preserves_sparse_positions_and_original_nodes(bool reflection)
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<CatalogPlanRow>().Positional();
        var catalog=Create(reflection,builder.Build());
        const string scope="auto:m:Rows";
        var first=catalog.Prepare(scope+"/e/m:Area",new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,2));
        var second=catalog.Prepare(scope+"/e/m:Area",new CatalogPlan<CatalogPlanRoot>.Binding.ByIndex(scope,4));
        CatalogPlanCounts.Reset();
        var b=catalog.Open(new CatalogPlanRoot
        {
            Buckets=new Dictionary<string,CatalogPlanBucket>(), Rows=[new("0",0),new("1",1),new("2",2),new("3",3),new("4",4)]
        });
        var a=catalog.Open(new CatalogPlanRoot
        {
            Buckets=new Dictionary<string,CatalogPlanBucket>(), Rows=[new("0",0),new("1",1),new("2",20)]
        });
        var comparison=catalog.CompareSelected(b,a,[first,second]);
        Assert.Equal(0,CatalogPlanCounts.Areas);
        var changes=comparison.Changes.ToArray();
        Assert.Equal(2,changes.Length);
        var modified=Assert.IsType<Change.Modified>(changes[0]);
        var removed=Assert.IsType<Change.Removed>(changes[1]);
        Assert.Equal(2,Assert.IsType<PathSegment.Index>(modified.Path.Parent!.LastSegment).Position);
        Assert.Equal(4,Assert.IsType<PathSegment.Index>(removed.Path.LastSegment).Position);
        Assert.Same(Assert.Single(first.Read(a)).Node,modified.After);
        Assert.True(comparison.After.TryGetNode(modified.Path,out var located));
        Assert.Same(modified.After,located);
        Assert.False(comparison.After.TryGetNode(removed.Path,out _));
        Assert.False(comparison.Before.TryGetNode(InspectionPath.Root.Append(new PathSegment.Member("Rows")).Append(new PathSegment.Index(0)),out _));
        var root=ProjectionSource.From(comparison);
        var rows=Assert.Single(root.EnumerateChildren(false)).EnumerateChildren(false).ToArray();
        Assert.Equal(2,rows[0].BeforeIndex);
        Assert.Equal(2,rows[0].AfterIndex);
        Assert.Equal(4,rows[1].BeforeIndex);
        Assert.Null(rows[1].AfterIndex);
        _=comparison.Project(changesOnly:false).Changes;
        Assert.Equal(3,CatalogPlanCounts.Areas);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Other);
        Assert.Throws<ArgumentException>(()=>catalog.CompareSelected(b,a,[first,first]));
        var all=catalog.Prepare(scope+"/e/m:Area",new CatalogPlan<CatalogPlanRoot>.Binding.All(scope));
        Assert.Throws<ArgumentException>(()=>catalog.CompareSelected(b,a,[all,first]));
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Persistent_tokens_decode_once_and_use_actual_key_comparer(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<CatalogPlanRow>().Key(x=>x.Id,StringComparer.OrdinalIgnoreCase,"case");
        var catalog=Create(reflection,builder.Build());
        const string outer="auto:m:Buckets";
        const string inner=outer+"/e/m:Rows";
        const string field=inner+"/e/m:Area";
        int calls=0;
        var custom=new CatalogKeyCodec.Typed<string>("custom",2,x=>x,x=>{calls++;return x;});
        var codecs=new Dictionary<string,CatalogKeyCodec>{{inner,custom}};
        var selected=catalog.PrepareTokens(field,[
            new CatalogPlan<CatalogPlanRoot>.PersistedBinding.ByToken(outer,new("string",1,"a")),
            new CatalogPlan<CatalogPlanRoot>.PersistedBinding.ByToken(inner,new("custom",2,"X"))],codecs);
        Assert.Equal(1,calls);
        Assert.Equal(0,CatalogPlanCounts.Areas+CatalogPlanCounts.Keys);
        Assert.Equal(1,Assert.IsType<InspectionNode.Scalar>(Assert.Single(selected.Read(catalog.Open(Root(1)))).Node).Value);
        Assert.Equal(20,Assert.IsType<InspectionNode.Scalar>(Assert.Single(selected.Read(catalog.Open(Root(20)))).Node).Value);
        Assert.Equal(1,calls);
        Assert.Equal(0,CatalogPlanCounts.Other);
        Assert.Throws<NotSupportedException>(()=>catalog.PrepareTokens(field,[
            new CatalogPlan<CatalogPlanRoot>.PersistedBinding.ByToken(outer,new("string",1,"a")),
            new CatalogPlan<CatalogPlanRoot>.PersistedBinding.ByToken(inner,new("custom",1,"X"))],codecs));
        Assert.Throws<ArgumentException>(()=>catalog.PrepareTokens(field,[
            new CatalogPlan<CatalogPlanRoot>.PersistedBinding.ByToken(inner,new("custom",2,"X")),
            new CatalogPlan<CatalogPlanRoot>.PersistedBinding.All(outer)],codecs));
        Assert.Equal(1,calls);
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Manifest_comes_from_effective_plan_and_detects_removed_fields_and_scope_changes(bool reflection)
    {
        CatalogPlanCounts.Reset();
        var original=Create(reflection);
        int scopeCalls=0;
        CatalogValueContract Value(CatalogPlan<CatalogPlanRoot>.Definition field)
            => new(field.Type==typeof(int)?"int32":field.Type==typeof(string)?"string":"explicit-test-contract",false);
        CatalogKeyContract Key(CatalogPlan<CatalogPlanRoot>.Step scope)
        {
            scopeCalls++;
            Assert.Equal(typeof(string),scope.KeyType);
            return new("string","ordinal-v1","string",1);
        }
        var before=original.CreateManifest("method",Value,Key);
        Assert.Equal(3,scopeCalls); // outer map, nested rows, root rows
        Assert.Equal(before.Fields.Select(f=>f.Id).Order(StringComparer.Ordinal),before.Fields.Select(f=>f.Id));
        Assert.Empty(before.CheckCompatibility(original.CreateManifest("method",Value,Key)));
        Assert.Equal(CatalogManifest.DifferenceKind.CatalogIdentity,
            Assert.Single(before.CheckCompatibility(original.CreateManifest("other",Value,Key))).Kind);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<CatalogPlanRow>().Member(x=>x.Other).Ignore();
        var smaller=Create(reflection,builder.Build()).CreateManifest("method",Value,Key);
        var removed=before.CheckCompatibility(smaller);
        Assert.Equal(2,removed.Length);
        Assert.All(removed,e=>Assert.Equal(CatalogManifest.DifferenceKind.MissingField,e.Kind));
        Assert.Empty(smaller.CheckCompatibility(before)); // additions retain old fixed selection
        var changed=original.CreateManifest("method",Value,step=>new("string","different-v2","string",1));
        Assert.Contains(before.CheckCompatibility(changed),e=>e.Kind==CatalogManifest.DifferenceKind.ScopeContract);
        var newValue=original.CreateManifest("method",f=>f.Id=="auto:m:Unselected"?new("int64",false):Value(f),Key);
        Assert.Equal(CatalogManifest.DifferenceKind.ValueContract,Assert.Single(before.CheckCompatibility(newValue)).Kind);
        Assert.Equal(0,CatalogPlanCounts.Keys+CatalogPlanCounts.Areas+CatalogPlanCounts.Other);
    }

}


[GenerateInspection]
public sealed record NullableCatalogRoot(NullableCatalogValue? Optional,int? Scalar);
public readonly record struct NullableCatalogValue(int Area)
{
    public int Unselected=>throw new InvalidOperationException("Unselected getter.");
}

public sealed class V4NullableCatalogTests
{
    private static CatalogPlan<NullableCatalogRoot> Create(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<NullableCatalogRoot>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<NullableCatalogRoot>));
        return Assert.IsType<GeneratedSchema<NullableCatalogRoot>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nullable_structural_field_keeps_static_leaves_and_distinguishes_null_ancestor(bool reflection)
    {
        var catalog=Create(reflection);
        const string id="auto:m:Optional/m:Area";
        Assert.Contains(catalog.Fields,f=>f.Id==id && f.Type==typeof(int));
        Assert.Contains(catalog.Fields,f=>f.Id=="auto:m:Scalar" && f.Type==typeof(int?));
        var selected=catalog.Prepare(id);
        var scalar=catalog.Prepare("auto:m:Scalar");
        var b=catalog.Open(new(new NullableCatalogValue(10),null));
        var a=catalog.Open(new(null,null));
        var present=Assert.Single(selected.Read(b));
        Assert.Equal(10,Assert.IsType<InspectionNode.Scalar>(present.Node).Value);
        Assert.Equal(CatalogPlan<NullableCatalogRoot>.Status.NullAncestor,Assert.Single(selected.Read(a)).Status);
        var nullScalar=Assert.Single(scalar.Read(a));
        Assert.Equal(CatalogPlan<NullableCatalogRoot>.Status.Present,nullScalar.Status);
        Assert.Null(Assert.IsType<InspectionNode.Scalar>(nullScalar.Node).Value);
        var comparison=catalog.CompareSelected(b,a,[selected]);
        var change=Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
        Assert.Equal("Optional",Assert.IsType<PathSegment.Member>(change.Path.LastSegment).Id);
        Assert.Same(present.Node,Assert.Single(Assert.IsType<InspectionNode.Group>(change.Before).Children));
        Assert.Null(Assert.IsType<InspectionNode.Scalar>(change.After).Value);
        var again=catalog.CompareSelected(b,catalog.Open(new(new NullableCatalogValue(12),null)),[selected]);
        var modified=Assert.IsType<Change.Modified>(Assert.Single(again.Changes));
        Assert.Same(present.Node,modified.Before);
        Assert.Equal(12,Assert.IsType<InspectionNode.Scalar>(modified.After).Value);
    }
}


public sealed class V4CatalogKeyCodecTests
{
    [Fact]
    public void Builtin_codecs_roundtrip_exact_types_and_reject_incompatible_tokens()
    {
        object[] values=[(byte)255,(sbyte)-128,(short)-32768,(ushort)65535,int.MinValue,uint.MaxValue,
            long.MinValue,ulong.MaxValue,Guid.Parse("e5b84762-8992-411f-bab1-5c5156287db7"),"日本語/%"];
        foreach(var value in values)
        {
            var codec=CatalogKeyCodec.Standard(value.GetType())!;
            Assert.Equal(value.GetType(),codec.KeyType);
            var token=codec.Encode(value);
            Assert.Equal(value,codec.Decode(token));
            Assert.Throws<NotSupportedException>(()=>codec.Decode(token with {Version=2}));
        }
        var integer=CatalogKeyCodec.Standard(typeof(int))!;
        Assert.Throws<OverflowException>(()=>integer.Decode(new("int32",1,"2147483648")));
        Assert.Throws<FormatException>(()=>integer.Decode(new("int32",1,"1,000")));
        Assert.Throws<ArgumentException>(()=>integer.Encode(1L));
        Assert.Null(CatalogKeyCodec.Standard(typeof(double)));
    }
}
