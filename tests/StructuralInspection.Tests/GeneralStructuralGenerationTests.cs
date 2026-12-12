using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public class V2OrdinaryBase
{
    public int BaseField;
    public virtual int Value { get; init; }
    public int Hidden => 1;
    [InspectionIgnore] public int IgnoredField;
    public static int Static => 1;
    public int this[int index] => index;
}
public sealed class V2OrdinaryDerived : V2OrdinaryBase
{
    public override int Value { get; init; }
    public new string Hidden { get; init; } = "";
    public int Extra { get; init; }
}
[GenerateInspection]
public readonly struct V2OrdinaryStruct(int value)
{
    public readonly int Field=value;
    public int Property=>Field+1;
}
public interface IV2Parent { int Value { get; } }
[GenerateInspection]
public interface IV2Child : IV2Parent { string Name { get; } }
public sealed record V2InterfaceImplementation(int Value,string Name,int Extra):IV2Child;
[GenerateInspection]
public sealed record V2OrdinaryRoot(V2OrdinaryDerived Derived,V2OrdinaryStruct Struct,IV2Child Interface);
public sealed class V2FieldKeyItem(int id,int area)
{
    [InspectionKey,InspectionIgnore] public readonly int Id=id;
    public readonly int Area=area;
}
[GenerateInspection]
public sealed record V2FieldKeyRoot(IReadOnlyList<V2FieldKeyItem> Items);

public sealed class GeneralStructuralGenerationTests
{
    [Fact]
    public void Declared_class_struct_and_interface_match_reflection()
    {
        var a=new V2OrdinaryRoot(new V2OrdinaryDerived{BaseField=1,Value=2,Hidden="a",Extra=3},
            new(4),new V2InterfaceImplementation(5,"b",6));
        var b=new V2OrdinaryRoot(new V2OrdinaryDerived{BaseField=7,Value=2,Hidden="c",Extra=8},
            new(9),new V2InterfaceImplementation(5,"d",10));
        Assert.Equal(ReflectionInspection.Inspect(a),a.Inspect());
        Assert.Equal(ReflectionInspection.Inspect(b),b.Inspect());
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        Assert.Equal(changes,a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray());
        Assert.Equal(6,changes.Length);
        V2OrdinaryBase left=a.Derived,right=b.Derived;
        Assert.Equal(ReflectionInspection.Inspect(left),left.Inspect());
        Assert.Single(left.CompareStructure(right).Changes);
        Assert.Equal(ReflectionInspection.Inspect(a.Interface),a.Interface.Inspect());
        Assert.Single(a.Interface.CompareStructure(b.Interface).Changes);
    }

    [Fact]
    public void Fields_and_ignored_key_members_are_independent_of_projection()
    {
        var a=new V2FieldKeyRoot([new(1,10),new(2,20)]);
        var b=new V2FieldKeyRoot([new(2,21),new(1,10)]);
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Collection(changes,c=>Assert.IsType<Modified>(c),c=>Assert.IsType<Reordered>(c));
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2FieldKeyItem>().Member(x=>x.Id).Include();
        builder.For<V2FieldKeyItem>().Member(x=>x.Area).Ignore();
        var options=builder.Build();
        Assert.Equal(ReflectionInspection.Inspect(a,options),a.Inspect(options));
        Assert.IsType<Reordered>(Assert.Single(a.CompareStructure(b,options).Changes));
    }

    [Fact]
    public void Inherited_ignored_fields_can_be_restored()
    {
        var a=new V2OrdinaryRoot(new V2OrdinaryDerived{IgnoredField=1},new(1),new V2InterfaceImplementation(1,"a",1));
        var b=a with {Derived=new V2OrdinaryDerived{IgnoredField=2}};
        Assert.Empty(a.CompareStructure(b).Changes);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2OrdinaryDerived>().Member(x=>x.IgnoredField).Include();
        var options=builder.Build();
        var change=Assert.IsType<Modified>(Assert.Single(a.CompareStructure(b,options).Changes));
        Assert.Equal("IgnoredField",Assert.IsType<Member>(change.Path.LastSegment!).Id);
        Assert.Equal(change,Assert.Single(ReflectionInspection.CompareStructure(a,b,options).Changes));
    }
}
