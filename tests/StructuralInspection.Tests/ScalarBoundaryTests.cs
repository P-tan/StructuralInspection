using System.Numerics;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public enum BoundaryMode:byte { Defined=1 }
[GenerateInspection]
public sealed record ScalarBoundaryRoot(bool Boolean,char Character,string? Text,
    sbyte SByte,byte Byte,short Int16,ushort UInt16,int Int32,uint UInt32,long Int64,ulong UInt64,
    nint Native,nuint UnsignedNative,Int128 Int128Value,UInt128 UInt128Value,
    Half HalfValue,float SingleValue,double DoubleValue,decimal DecimalValue,BigInteger Big,Complex ComplexValue,
    DateTime DateTimeValue,DateTimeOffset Offset,DateOnly Date,TimeOnly Time,TimeSpan Duration,Guid Identifier,BoundaryMode Mode);

public sealed class ScalarBoundaryTests
{
    [Fact]
    public void All_registered_scalar_types_preserve_domains_and_boundary_changes_in_four_paths()
    {
        var a=new ScalarBoundaryRoot(false,char.MinValue,null,sbyte.MinValue,byte.MinValue,short.MinValue,ushort.MinValue,
            int.MinValue,uint.MinValue,long.MinValue,ulong.MinValue,nint.MinValue,nuint.MinValue,Int128.MinValue,UInt128.MinValue,
            Half.NegativeInfinity,float.NegativeInfinity,double.NegativeInfinity,decimal.MinValue,-BigInteger.Pow(2,256),
            new Complex(-1,-2),DateTime.MinValue,DateTimeOffset.MinValue,DateOnly.MinValue,TimeOnly.MinValue,TimeSpan.MinValue,
            Guid.Empty,BoundaryMode.Defined);
        var b=new ScalarBoundaryRoot(true,char.MaxValue,"",sbyte.MaxValue,byte.MaxValue,short.MaxValue,ushort.MaxValue,
            int.MaxValue,uint.MaxValue,long.MaxValue,ulong.MaxValue,nint.MaxValue,nuint.MaxValue,Int128.MaxValue,UInt128.MaxValue,
            Half.PositiveInfinity,float.PositiveInfinity,double.PositiveInfinity,decimal.MaxValue,BigInteger.Pow(2,256),
            new Complex(1,2),DateTime.MaxValue,DateTimeOffset.MaxValue,DateOnly.MaxValue,TimeOnly.MaxValue,TimeSpan.MaxValue,
            Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),(BoundaryMode)255);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ScalarBoundaryRoot>().Member(x=>x.Text).Include();
        var options=builder.Build();
        var at=Assert.IsType<Group>(a.Inspect(options));
        var bt=Assert.IsType<Group>(b.Inspect(options));
        Assert.Equal(28,at.Children.Count);
        Assert.Equal(28,bt.Children.Count);
        Assert.Equal(a.Inspect(),at);
        Assert.Equal(b.Inspect(),bt);
        Assert.Equal(at,ReflectionInspection.Inspect(a,options));
        Assert.Equal(bt,ReflectionInspection.Inspect(b,options));
        foreach(var child in at.Children)
        {
            var member=Assert.IsType<Member>(child.Segment);
            var value=Assert.IsType<Scalar>(child);
            var declared=typeof(ScalarBoundaryRoot).GetProperty(member.OriginalName)!.PropertyType;
            Assert.Equal(declared,value.DeclaredType);
            Assert.Equal(typeof(ScalarBoundaryRoot).GetProperty(member.OriginalName)!.GetValue(a),value.Value);
        }
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(28,changes.Length);
        Assert.All(changes,c=>Assert.IsType<Modified>(c));
        Assert.Equal(changes,a.CompareStructure(b,options).Changes.ToArray());
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(changes,at.CompareStructure(bt).Changes.ToArray());
        Assert.Empty(a.CompareStructure(a with {},options).Changes);
        Assert.Equal(at.GetHashCode(),(a with {}).Inspect(options).GetHashCode());
    }
}
