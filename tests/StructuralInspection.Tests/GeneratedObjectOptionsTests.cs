using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed record GeneratedOptionChild(int Value,string Text);
[GenerateInspection]
public sealed record GeneratedOptionRoot(GeneratedOptionChild Child,int Count,
    [property:InspectionIgnore] int Hidden);

[GenerateInspection]
public sealed record GeneratedOptionTracked(int AFirst)
{
    [InspectionIgnore] public int Reads { get; private set; }
    public int ZLast { get { Reads++;return AFirst; } }
}

public sealed class GeneratedObjectOptionsTests
{
    [Fact]
    public void Configured_generated_and_reflection_scalar_object_plans_agree()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GeneratedOptionRoot>().Member(x=>x.Hidden).Include();
        builder.For<GeneratedOptionRoot>().Member(x=>x.Count).Ignore();
        builder.For<GeneratedOptionChild>().Member(x=>x.Text)
            .Equality(StringComparer.OrdinalIgnoreCase,"text-v1")
            .Formatter((v,_)=>v.ToUpperInvariant()).DisplayName("Label");
        var options=builder.Build();
        var a=new GeneratedOptionRoot(new(1,"a"),10,20);
        var b=new GeneratedOptionRoot(new(2,"A"),11,21);
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        Assert.Equal(ReflectionInspection.Inspect(a,options),before);
        Assert.Equal(ReflectionInspection.Inspect(b,options),after);
        var changes=a.Diff(b,options).ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Equal(changes,ReflectionInspection.Diff(a,b,options).ToArray());
        Assert.Equal(changes,before.Diff(after).ToArray());
        var child=Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(before).Children,
            n=>n.Segment is Member m&&m.Id=="Child"));
        var text=Assert.Single(child.Children,n=>n.Segment is Member m&&m.Id=="Text");
        Assert.Equal("Label",text.Segment.RenderLabel());
        Assert.Equal("A",Assert.IsType<Scalar>(text).RenderValue(PresentationContext.Current));
        Assert.Equal(a.Inspect(),a.Inspect(InspectionOptions.Empty));
        Assert.Equal(a.Diff(b).ToArray(),a.Diff(b,InspectionOptions.Empty).ToArray());
    }

    [Fact]
    public void Configured_diff_is_deferred_and_short_circuits()
    {
        var a=new GeneratedOptionTracked(1);
        var b=new GeneratedOptionTracked(2);
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GeneratedOptionTracked>().Member(x=>x.AFirst).DisplayName("First");
        var changes=a.Diff(b,builder.Build());
        Assert.Equal(0,a.Reads);
        Assert.True(changes.Any());
        Assert.Equal(0,a.Reads);
        Assert.Equal(2,changes.Count());
        Assert.Equal(1,a.Reads);
    }

    [Fact]
    public void Atomic_override_and_collection_projection_are_explicit()
    {
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GeneratedOptionChild>().Atomic();
        var a=new GeneratedOptionRoot(new(1,"a"),1,1);
        var b=a with {Child=new(2,"a")};
        var modified=Assert.IsType<Modified>(Assert.Single(a.Diff(b,builder.Build())));
        Assert.Equal(Scalar.Create(new Member("Child"),a.Child),modified.Before);
        Assert.Equal(Scalar.Create(new Member("Child"),b.Child),modified.After);
        var configured=InspectionOptions.CreateBuilder();
        configured.For<DescriptorRoot>().Member(x=>x.Values).DisplayName("Configured values");
        var collection=new DescriptorRoot([],[]);
        var group=Assert.IsType<Group>(collection.Inspect(configured.Build()));
        Assert.Equal("Configured values",Assert.Single(group.Children,x=>x.Segment is Member m&&m.Id=="Values").Segment.RenderLabel());
    }
}
