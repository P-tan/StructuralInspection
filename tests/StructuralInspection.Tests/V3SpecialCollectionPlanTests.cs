using StructuralInspection.Generated;
using ValueCollections;
using Xunit;
using Delta=StructuralInspection.Change;

namespace StructuralInspection.Tests;

public sealed class V3SpecialCollectionPlanTests
{
    private static readonly GeneratedSchema<string> Text=GeneratedSchema<string>.Scalar(null,null,null);
    private static void Verify<T>(GeneratedSchema<T> schema,T before,T after)
    {
        var b=schema.Inspect(before);
        var a=schema.Inspect(after);
        Assert.Equal(b,ReflectionInspection.Inspect(before));
        Assert.Equal(a,ReflectionInspection.Inspect(after));
        var expected=b.CompareStructure(a).Changes.ToArray();
        Assert.Equal(expected,schema.CompareStructure(before,after).Changes.ToArray());
        Assert.Equal(expected,ReflectionInspection.CompareStructure(before,after).Changes.ToArray());
    }

    [Flags]
    public enum Bits:sbyte { A=1,B=2,High=unchecked((sbyte)128) }

    [Fact]
    public void Flags_include_unnamed_bits_and_signed_width()
    {
        static ulong ToBits(Bits v)=>unchecked((byte)v);
        static Bits FromBits(ulong v)=>unchecked((Bits)(sbyte)v);
        var schema=GeneratedSchemaFactory.Flags<Bits>(
            ToBits,FromBits,null);
        Verify(schema,Bits.A|Bits.High,Bits.B|(Bits)4);
        Verify(schema,(Bits)0,Bits.High);
    }

    [Fact]
    public void Unknown_map_requires_an_identifiable_key_policy()
    {
        var map = new ValueMultiMap<string,string>([new("A","x")],StringComparer.OrdinalIgnoreCase,StringComparer.Ordinal);
        Assert.Throws<NotSupportedException>(() => ReflectionInspection.Inspect(map));
    }

    [Fact]
    public void Queue_exposed_as_a_sequence_uses_declared_element_comparison()
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        IReadOnlyCollection<(string Element,string Priority)> left =
            new ValuePriorityQueue<string,string>([("a","p")],comparer,comparer,comparer);
        IReadOnlyCollection<(string Element,string Priority)> right =
            new ValuePriorityQueue<string,string>([("A","p")],comparer,comparer,comparer);
        var options = InspectionConfiguration.CreateBuilder();
        options.For<(string Element,string Priority)>().Atomic();
        Assert.Single(ReflectionInspection.CompareStructure(left,right,options.Build()).Changes);
    }
}
