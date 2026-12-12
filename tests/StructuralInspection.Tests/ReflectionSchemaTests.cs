using System.Numerics;
using System.Reflection;
using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V2ScalarRegistrySample(Half HalfValue, Int128 Wide, UInt128 UnsignedWide,
    nint Native, nuint UnsignedNative, BigInteger Big, Complex ComplexValue,
    DateOnly Date, int? Optional);

public sealed class ReflectionSchemaTests
{
    private enum Mode { A }
    [Flags] private enum Bits { A=1,B=2 }
    private class Parent
    {
        public int Value => throw new InvalidOperationException("Getter must not run.");
        public int Hidden => 1;
    }
    private sealed class Child : Parent
    {
        public new string Hidden => "";
        public int Field = 1;
        public static int Static => 1;
        private int Private => 1;
        public int this[int i] => i;
    }

    private interface ILeft { int X { get; } }
    private interface IRight { int X { get; } }
    private interface IAmbiguous : ILeft, IRight { }
    private interface IResolved : ILeft, IRight { new int X { get; } }
    private interface IInheritedResolution : IResolved { }

    public static IEnumerable<object[]> KnownScalars()
    {
        Type[] types=[typeof(bool),typeof(char),typeof(string),typeof(sbyte),typeof(byte),
            typeof(short),typeof(ushort),typeof(int),typeof(uint),typeof(long),typeof(ulong),
            typeof(nint),typeof(nuint),typeof(Int128),typeof(UInt128),typeof(Half),typeof(float),
            typeof(double),typeof(decimal),typeof(BigInteger),typeof(Complex),typeof(DateTime),
            typeof(DateTimeOffset),typeof(DateOnly),typeof(TimeOnly),typeof(TimeSpan),typeof(Guid),typeof(Mode)];
        return types.Select(t=>new object[]{t});
    }

    [Theory]
    [MemberData(nameof(KnownScalars))]
    public void Explicit_scalar_registry_classifies_clr_types(Type type)
    {
        Assert.Equal(SchemaShape.Scalar,ReflectionSchema.Get(type).Shape);
    }

    [Fact]
    public void Structural_and_collection_shapes_are_distinct()
    {
        Assert.Equal(SchemaShape.Flags,ReflectionSchema.Get(typeof(Bits)).Shape);
        Assert.Equal(SchemaShape.Nullable,ReflectionSchema.Get(typeof(int?)).Shape);
        Assert.Equal(typeof(int),Assert.Single(ReflectionSchema.Get(typeof(int?)).Arguments));
        Assert.Equal(SchemaShape.Object,ReflectionSchema.Get(typeof((int,int))).Shape);
        Assert.Equal(SchemaShape.Object,ReflectionSchema.Get(typeof(Child)).Shape);
        Assert.Equal(SchemaShape.Sequence,ReflectionSchema.Get(typeof(int[])).Shape);
        Assert.Equal(SchemaShape.Sequence,ReflectionSchema.Get(typeof(ValueStack<int>)).Shape);
        Assert.Equal(SchemaShape.Map,ReflectionSchema.Get(typeof(Dictionary<string,int>)).Shape);
        Assert.Equal(SchemaShape.Set,ReflectionSchema.Get(typeof(HashSet<string?>)).Shape);
        Assert.Equal(SchemaShape.Map,ReflectionSchema.Get(typeof(IValueMultiMap<string,int>)).Shape);
        Assert.Equal(SchemaShape.Sequence,ReflectionSchema.Get(typeof(IValuePriorityQueue<int,int>)).Shape);
        Assert.Throws<NotSupportedException>(()=>ReflectionSchema.Get(typeof(int[,])));
        Assert.Throws<NotSupportedException>(()=>ReflectionSchema.Get(typeof(Span<int>)));
        Assert.Throws<NotSupportedException>(()=>ReflectionSchema.Get(typeof(List<>)));
    }

    [Fact]
    public void Schema_discovers_declared_members_without_reading_values()
    {
        var schema=ReflectionSchema.Get(typeof(Child));
        Assert.Same(schema,ReflectionSchema.Get(typeof(Child)));
        Assert.Equal(new[]{"Field","Hidden","Value"},schema.Members.Select(m=>m.Name));
        Assert.IsAssignableFrom<FieldInfo>(schema.Members[0].Member);
        Assert.Equal(typeof(Child),schema.Members[1].Member.DeclaringType);
        Assert.Equal(typeof(string),schema.Members[1].ValueType);
        Assert.Equal(typeof(Parent),schema.Members[2].Member.DeclaringType);
        Assert.Equal(new[]{"Hidden","Value"},ReflectionSchema.Get(typeof(Parent)).Members.Select(m=>m.Name));
        Assert.Throws<NotSupportedException>(()=>ReflectionSchema.Get(typeof(IAmbiguous)));
        var resolved=Assert.Single(ReflectionSchema.Get(typeof(IInheritedResolution)).Members);
        Assert.Equal(typeof(IResolved),resolved.Member.DeclaringType);
    }

    [Fact]
    public void Generated_known_scalars_preserve_declared_domains_and_tree_parity()
    {
        var a=new V2ScalarRegistrySample((Half)1,(Int128)2,(UInt128)3,(nint)4,(nuint)5,new BigInteger(6),new Complex(7,8),new DateOnly(2026,1,1),9);
        var b=a with {Wide=10,ComplexValue=new Complex(7,9),Optional=null};
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.All(tree.Children,c=>Assert.IsType<Scalar>(c));
        var nullable=Assert.IsType<Scalar>(tree.Children.Single(c=>c.Segment is Member m && m.Id=="Optional"));
        Assert.Equal(typeof(int?),nullable.DeclaredType);
        Assert.Equal(Scalar.Create<int?>(nullable.Segment,9),nullable);
        Assert.Equal(a.CompareStructure(b).Changes.ToArray(),a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray());
        Assert.Equal(3,a.CompareStructure(b).Changes.Count());
    }
}
