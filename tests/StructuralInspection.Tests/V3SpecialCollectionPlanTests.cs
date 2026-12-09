using StructuralInspection.V3;
using ValueCollections;
using Xunit;
using Delta=StructuralInspection.V3.Change;

namespace StructuralInspection.Tests;

public sealed class V3SpecialCollectionPlanTests
{
    private static readonly GeneratedSchema<string> Text=GeneratedSchema<string>.Scalar(v=>InspectionRuntime.InspectScalar(v,null,null));
    private static void Verify<T>(GeneratedSchema<T> schema,T before,T after)
    {
        var b=schema.InspectV3(before);
        var a=schema.InspectV3(after);
        Assert.Equal(b,ReflectionInspection.InspectV3(before));
        Assert.Equal(a,ReflectionInspection.InspectV3(after));
        var expected=b.Diff(a).ToArray();
        Assert.Equal(expected,schema.DiffV3(before,after).ToArray());
        Assert.Equal(expected,ReflectionInspection.DiffV3(before,after).ToArray());
    }

    [Flags]
    public enum Bits:sbyte { A=1,B=2,High=unchecked((sbyte)128) }

    [Fact]
    public void Flags_include_unnamed_bits_and_signed_width()
    {
        static ulong ToBits(Bits v)=>unchecked((byte)v);
        static Bits FromBits(ulong v)=>unchecked((Bits)(sbyte)v);
        var schema=GeneratedShapes.Flags<Bits>(
            v=>InspectionRuntime.InspectFlags(ToBits(v),FromBits,null),
            (a,b,p)=>InspectionRuntime.DiffFlags(ToBits(a),ToBits(b),p,FromBits,null),
            ToBits,FromBits,null);
        Verify(schema,Bits.A|Bits.High,Bits.B|(Bits)4);
        Verify(schema,(Bits)0,Bits.High);
    }

    [Fact]
    public void MultiMap_preserves_inner_membership_and_empty_policy_boundary()
    {
        var set=GeneratedShapes.Set<IValueSet<string>,string>(v=>v,()=>Text,null,null);
        var schema=GeneratedShapes.MultiMap<ValueMultiMap<string,string>,string,string>(v=>v,()=>set,null,null);
        var c=StringComparer.OrdinalIgnoreCase;
        Verify(schema,new([new("A","x")],c,c),new([new("a","X"),new("B","y")],c,c));
        Verify(schema,new([],c,c),ValueMultiMap<string,string>.Empty);
    }

    [Fact]
    public void PriorityQueue_preserves_fifo_and_empty_ordering_boundary()
    {
        var schema=GeneratedShapes.PriorityQueue<ValuePriorityQueue<string,string>,string,string>(v=>v,()=>Text,()=>Text);
        var c=StringComparer.OrdinalIgnoreCase;
        Verify(schema,new([("a","x"),("b","X")],c,c,c),new([("A","X"),("changed","x"),("c","y")],c,c,c));
        var reverse=Comparer<string>.Create((a,b)=>c.Compare(b,a));
        Verify(schema,new([],c,c,c),new([],reverse,c,c));
    }
}
