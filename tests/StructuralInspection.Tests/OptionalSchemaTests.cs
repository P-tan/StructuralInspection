using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed record OptionalPayload(int Count,IReadOnlyList<int> Values);
[GenerateInspection]
public sealed record OptionalRoot(int Id,
    [property:InspectionIgnore] OptionalPayload Payload,
    [property:InspectionIgnore] object Unsupported);
[InspectionAtomic]
public sealed record AtomicPayload(int Count);
[GenerateInspection]
public sealed record DecompositionRoot(AtomicPayload Atomic,
    [property:InspectionStructural] AtomicPayload Expanded);
[GenerateInspection]
public sealed record IdentityValidationRoot(IReadOnlyList<OptionalPayload> Items);

public sealed class OptionalSchemaTests
{
    [Fact]
    public void Supported_ignored_structural_graph_is_available_without_default_projection()
    {
        var a=new OptionalRoot(1,new(2,[3]),new object());
        var b=new OptionalRoot(1,new(4,[5]),new object());
        Assert.Empty(a.CompareStructure(b).Changes);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<OptionalRoot>().Member(x=>x.Payload).Include();
        var options=builder.Build();
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        Assert.Equal(ReflectionInspection.Inspect(a,options),before);
        Assert.Equal(ReflectionInspection.Inspect(b,options),after);
        var diff=a.CompareStructure(b,options).Changes.ToArray();
        Assert.Equal(2,diff.Length);
        Assert.Equal(diff,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(diff,before.CompareStructure(after).Changes.ToArray());
        builder.For<OptionalRoot>().Member(x=>x.Unsupported).Include();
        Assert.Throws<NotSupportedException>(()=>a.Inspect(builder.Build()));
    }

    [Fact]
    public void Member_structural_attribute_overrides_type_atomic_attribute()
    {
        var a=new DecompositionRoot(new(1),new(2));
        var b=new DecompositionRoot(new(3),new(4));
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.IsType<Scalar>(tree.Children[0]);
        Assert.IsType<Group>(tree.Children[1]);
        Assert.Equal(tree,ReflectionInspection.Inspect(a));
        Assert.Equal(a.CompareStructure(b).Changes.ToArray(),ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<DecompositionRoot>().Member(x=>x.Expanded).Include();
        Assert.Equal(tree,a.Inspect(builder.Build()));
    }

    [Fact]
    public void Identity_override_on_atomic_collection_is_rejected_before_traversal()
    {
        var a=new IdentityValidationRoot([]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<IdentityValidationRoot>().Member(x=>x.Items).Atomic().Elements<OptionalPayload>().Key(x=>x.Count);
        var options=builder.Build();
        Assert.Throws<InvalidOperationException>(()=>a.Inspect(options));
        Assert.Throws<InvalidOperationException>(()=>a.CompareStructure(a,options).Changes);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(a,options));
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(a,a,options).Changes);
    }
}
