using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[InspectionAtomic]
public sealed record V2AtomicOptionsPayload(int X,int Y);

[GenerateInspection]
public sealed record V2AtomicOptionsRoot(V2AtomicOptionsPayload A,
    [property:InspectionAtomic] V2UnannotatedPayload B,
    [property:InspectionAtomic] object Unavailable);

public sealed record V2UnannotatedPayload(int X,int Y);

[GenerateInspection]
[InspectionAtomic]
public sealed record V2AtomicRoot(int X,int Y);

[GenerateInspection]
public sealed record V2AtomicKeyRoot(IReadOnlyList<V2AtomicOptionsPayload> Items);

public sealed class DecompositionOptionsTests
{
    [Fact]
    public void Dynamic_structural_overrides_type_and_member_atomic_defaults()
    {
        var a=new V2AtomicOptionsRoot(new(1,2),new(3,4),new object());
        var b=a with { A=new(2,2),B=new(4,4) };
        var before=Assert.IsType<Group>(a.Inspect());
        Assert.All(before.Children,x=>Assert.IsType<Scalar>(x));
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2AtomicOptionsPayload>().Structural();
        builder.For<V2AtomicOptionsRoot>().Member(x=>x.B).Structural();
        var options=builder.Build();
        var at=a.Inspect(options);
        var bt=b.Inspect(options);
        Assert.Equal(ReflectionInspection.Inspect(a,options),at);
        Assert.Equal(ReflectionInspection.Inspect(b,options),bt);
        var changes=a.CompareStructure(b,options).Changes.ToArray();
        Assert.Equal(2,changes.Length);
        Assert.All(changes,c=>
        {
            Assert.IsType<Modified>(c);
            Assert.Equal(2,c.Path.Count);
            Assert.Equal("X",Assert.IsType<Member>(c.Path.LastSegment!).Id);
        });
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(changes,at.CompareStructure(bt).Changes.ToArray());
        Assert.All(a.CompareStructure(b).Changes,c=>Assert.Single(c.Path));
    }

    [Fact]
    public void Member_atomic_option_takes_precedence_over_type_structural_option()
    {
        var a=new V2AtomicOptionsRoot(new(1,2),new(3,4),new object());
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2AtomicOptionsPayload>().Structural();
        builder.For<V2AtomicOptionsRoot>().Member(x=>x.A).Atomic();
        var options=builder.Build();
        Assert.Equal(a.Inspect(),a.Inspect(options));
        Assert.Equal(a.Inspect(),ReflectionInspection.Inspect(a,options));
    }

    [Fact]
    public void Atomic_root_can_be_structurally_projected_without_reflection()
    {
        var a=new V2AtomicRoot(1,2);
        var b=new V2AtomicRoot(3,2);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2AtomicRoot>().Structural().Member(x=>x.Y).Ignore();
        var options=builder.Build();
        Assert.IsType<Scalar>(a.Inspect());
        var group=Assert.IsType<Group>(a.Inspect(options));
        Assert.Single(group.Children);
        Assert.Equal(group,ReflectionInspection.Inspect(a,options));
        Assert.Equal(a.CompareStructure(b,options).Changes.ToArray(),ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal("X",Assert.IsType<Member>(Assert.Single(a.CompareStructure(b,options).Changes).Path.LastSegment!).Id);
    }

    [Fact]
    public void Unavailable_structural_alternative_never_invalidates_default_atomic_generation()
    {
        var a=new V2AtomicOptionsRoot(new(1,2),new(3,4),new object());
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2AtomicOptionsRoot>().Member(x=>x.Unavailable).Structural();
        var options=builder.Build();
        Assert.Throws<NotSupportedException>(()=>a.Inspect(options));
        Assert.Throws<NotSupportedException>(()=>a.CompareStructure(a,options).Changes);
        Assert.Throws<NotSupportedException>(()=>ReflectionInspection.Inspect(a,options));
        Assert.IsType<Group>(a.Inspect());
    }

    [Fact]
    public void Key_access_is_independent_of_atomic_element_decomposition()
    {
        var a=new V2AtomicKeyRoot([new(1,10),new(2,20)]);
        var b=new V2AtomicKeyRoot([new(2,21),new(1,10)]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2AtomicOptionsPayload>().Key(x=>x.X);
        var options=builder.Build();
        var changes=a.CompareStructure(b,options).Changes.ToArray();
        Assert.Collection(changes,c=>Assert.IsType<Modified>(c),c=>Assert.IsType<Reordered>(c));
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(changes,a.Inspect(options).CompareStructure(b.Inspect(options)).Changes.ToArray());
    }

    [Fact]
    public void Scalar_equality_cannot_be_combined_with_structural_decomposition()
    {
        var a=new V2AtomicRoot(1,2);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<V2AtomicRoot>().Structural().Equality(EqualityComparer<V2AtomicRoot>.Default);
        var options=builder.Build();
        Assert.Throws<InvalidOperationException>(()=>a.Inspect(options));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(a,options));
    }
}
