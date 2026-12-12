using StructuralInspection.Generated;
using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;
using Delta = StructuralInspection.Change;

namespace StructuralInspection.Tests;

public sealed class V3KeyedPlanTests
{
    private static readonly GeneratedSchema<string> Text = GeneratedSchema<string>.Scalar(null,null,null);

    private static void Verify<T>(GeneratedSchema<T> schema,T before,T after,InspectionConfiguration? options=null)
    {
        var b=schema.Inspect(before,options);
        var a=schema.Inspect(after,options);
        Assert.Equal(b,ReflectionInspection.Inspect(before,options));
        Assert.Equal(a,ReflectionInspection.Inspect(after,options));
        var expected=b.CompareStructure(a).Changes.ToArray();
        Assert.Equal(expected,schema.CompareStructure(before,after,options).Changes.ToArray());
        Assert.Equal(expected,ReflectionInspection.CompareStructure(before,after,options).Changes.ToArray());
    }

    [Fact]
    public void Ordered_map_preserves_both_actual_keys_and_reorder()
    {
        var schema=GeneratedSchemaFactory.Map<OrderedDictionary<string,string>,string,string>(v=>v,()=>Text,null,null);
        var b=new OrderedDictionary<string,string>(StringComparer.OrdinalIgnoreCase) { ["A"]="one", ["B"]="two" };
        var a=new OrderedDictionary<string,string>(StringComparer.OrdinalIgnoreCase) { ["b"]="two", ["a"]="new" };
        Verify(schema,b,a);
        var changes=schema.CompareStructure(b,a).Changes.ToArray();
        Assert.Collection(changes,
            c=> {
                var m=Assert.IsType<Delta.Modified>(c);
                Assert.Equal("A",Assert.IsType<Segment.Key>(m.Before.Segment).Value);
                Assert.Equal("a",Assert.IsType<Segment.Key>(m.After.Segment).Value);
            },
            c=>Assert.IsType<Delta.Reordered>(c));
    }

    [Fact]
    public void Set_membership_is_separate_from_scalar_equality()
    {
        var schema=GeneratedSchemaFactory.Set<HashSet<string?>,string?>(v=>v,
            ()=>GeneratedSchema<string?>.Scalar(null,null,null),null,null);
        var b=new HashSet<string?>(StringComparer.OrdinalIgnoreCase) { null,"A","gone" };
        var a=new HashSet<string?>(StringComparer.OrdinalIgnoreCase) { null,"a","new" };
        Verify(schema,b,a);
        var modified=Assert.IsType<Delta.Modified>(Assert.Single(schema.CompareStructure(b,a).Changes,x=>x is Delta.Modified));
        Assert.Equal("A",Assert.IsType<Node.Scalar>(modified.Before).Value);
        Assert.Equal("a",Assert.IsType<Node.Scalar>(modified.After).Value);
        Verify(schema,b,new HashSet<string?>(b,StringComparer.Ordinal));
    }

    [Fact]
    public void Computed_key_sequence_matches_reflection_and_snapshot()
    {
        var schema=GeneratedSchemaFactory.Sequence<string[],string>(v=>v,()=>Text);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<string>().KeyBy(v=>v[..1],StringComparer.OrdinalIgnoreCase);
        var options=builder.Build();
        Verify(schema,new[]{"A1","B1"},new[]{"b2","a1"},options);
    }
}
