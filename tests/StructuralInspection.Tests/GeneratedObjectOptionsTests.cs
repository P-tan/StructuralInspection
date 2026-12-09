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
            .Equality(StringComparer.OrdinalIgnoreCase,"text-v1");
        var presentation=PresentationOptions.CreateBuilder();
        presentation.For<GeneratedOptionChild>().Member(x=>x.Text)
            .Formatter((v,_)=>v.ToUpperInvariant()).DisplayName("Label");
        var display= presentation.Build();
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
        foreach(var snapshot in new[]{before,ReflectionInspection.Inspect(a,options)})
        {
            var child=Assert.Single(snapshot.Project()!.Children,n=>n.Origin.Node.Segment is Member m&&m.Id=="Child");
            var text=Assert.Single(child.Children,n=>n.Origin.Node.Segment is Member m&&m.Id=="Text");
            Assert.Equal("Label",text.GetDisplayName(PresentationContext.Current,display));
            Assert.Equal("A",text.GetDisplayValue(PresentationContext.Current,display));
        }
        Assert.Equal(a.Inspect(),a.Inspect(InspectionOptions.Empty));
        Assert.Equal(a.Diff(b).ToArray(),a.Diff(b,InspectionOptions.Empty).ToArray());
    }

    [Fact]
    public void Configured_diff_is_deferred_and_short_circuits()
    {
        var a=new GeneratedOptionTracked(1);
        var b=new GeneratedOptionTracked(2);
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GeneratedOptionTracked>().Member(x=>x.AFirst).Include();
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
        var configured=PresentationOptions.CreateBuilder();
        configured.For<DescriptorRoot>().Member(x=>x.Values).DisplayName("Configured values");
        var collection=new DescriptorRoot([],[]);
        var group=collection.Inspect().Project()!;
        Assert.Equal("Configured values",Assert.Single(group.Children,x=>x.Origin.Node.Segment is Member m&&m.Id=="Values").GetDisplayName(PresentationContext.Current,configured.Build()));
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Root_null_transition_is_one_change_in_all_comparison_paths(bool reverse,bool configured)
    {
        var value=new GeneratedOptionRoot(new(1,"a"),2,3);
        GeneratedOptionRoot before=reverse?value:null!;
        GeneratedOptionRoot after=reverse?null!:value;
        var builder=InspectionOptions.CreateBuilder();
        builder.For<GeneratedOptionRoot>().Member(x=>x.Hidden).Include();
        var options=configured?builder.Build():InspectionOptions.Empty;
        var b=before.Inspect(options);
        var a=after.Inspect(options);
        Assert.Equal(b,ReflectionInspection.Inspect(before,options));
        Assert.Equal(a,ReflectionInspection.Inspect(after,options));
        var expected=Assert.IsType<Modified>(Assert.Single(b.Diff(a)));
        Assert.True(expected.Path.IsRoot);
        Assert.Null(Assert.IsType<Scalar>(reverse?expected.After:expected.Before).Value);
        Assert.IsType<Group>(reverse?expected.Before:expected.After);
        Assert.Equal(expected,Assert.Single(before.Diff(after,options)));
        Assert.Equal(expected,Assert.Single(ReflectionInspection.Diff(before,after,options)));
        Assert.Equal(expected,Assert.Single(before.Compare(after,options).Changes));
        Assert.Equal(expected,Assert.Single(ReflectionInspection.Compare(before,after,options).Changes));
        Assert.Empty(((GeneratedOptionRoot)null!).Diff(null!,options));
        Assert.Empty(ReflectionInspection.Diff<GeneratedOptionRoot>(null!,null!,options));
    }
}
