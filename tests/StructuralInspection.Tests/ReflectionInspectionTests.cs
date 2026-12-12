using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V2ReflectionParitySample(int Zeta,string Label,int? Optional);

public sealed class ReflectionInspectionTests
{
    private class Base
    {
        public int BaseValue { get; init; }
    }
    private sealed class Derived : Base
    {
        public int Field;
        public int Extra { get; init; }
        public Derived(int field) => Field=field;
    }
    private sealed class Configured
    {
        public string Text { get; init; } = "";
        [InspectionIgnore] public int Hidden { get; init; }
        public int ZIgnored => throw new InvalidOperationException("Excluded getter");
    }
    private sealed class Tracked(int first,int last)
    {
        public int Reads;
        [InspectionIgnore] public int IgnoredReads => Reads;
        public int AFirst => first;
        public int ZLast { get { Reads++; return last; } }
    }
    private sealed class Node
    {
        public int AValue { get; init; }
        public Node? Left { get; set; }
        public Node? Right { get; set; }
    }
    private readonly struct SampleStruct(int value)
    {
        public readonly int Field=value;
        public int Property=>Field+1;
    }
    private sealed class Empty;
    private sealed class UnsupportedMember
    {
        [InspectionIgnore] public Span<int> Unrepresentable => throw new InvalidOperationException("Must not run");
        public int Valid=>1;
    }

    [Fact]
    public void Generated_reflection_and_tree_diff_agree_on_scalar_object_domain()
    {
        var a=new V2ReflectionParitySample(1,"a",3);
        var b=new V2ReflectionParitySample(2,"b",null);
        var direct=a.CompareStructure(b).Changes.ToArray();
        var reflected=ReflectionInspection.CompareStructure(a,b).Changes.ToArray();
        Assert.Equal(a.Inspect(),ReflectionInspection.Inspect(a));
        Assert.Equal(b.Inspect(),ReflectionInspection.Inspect(b));
        Assert.Equal(direct,reflected);
        Assert.Equal(direct,ReflectionInspection.Inspect(a).CompareStructure(ReflectionInspection.Inspect(b)).Changes.ToArray());
    }

    [Fact]
    public void Declared_type_and_public_fields_are_respected()
    {
        Base a=new Derived(1){BaseValue=3,Extra=4};
        Base b=new Derived(2){BaseValue=3,Extra=5};
        var baseTree=Assert.IsType<Group>(ReflectionInspection.Inspect(a));
        Assert.Equal("BaseValue",Assert.IsType<Member>(Assert.Single(baseTree.Children).Segment).Id);
        Assert.Empty(ReflectionInspection.CompareStructure(a,b).Changes);
        Assert.Equal(2,ReflectionInspection.CompareStructure((Derived)a,(Derived)b).Changes.Count());
        var s=new SampleStruct(7);
        var group=Assert.IsType<Group>(ReflectionInspection.Inspect(s));
        Assert.Equal(new[]{"Field","Property"},group.Children.Select(x=>Assert.IsType<Member>(x.Segment).Id));
        Assert.Equal(2,ReflectionInspection.CompareStructure(s,new SampleStruct(9)).Changes.Count());
    }

    [Fact]
    public void Options_control_projection_equality_and_display_without_reading_excluded_getters()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Configured>().Member(x=>x.ZIgnored).Ignore();
        builder.For<Configured>().Member(x=>x.Hidden).Include();
        builder.For<Configured>().Member(x=>x.Text)
            .Equality(StringComparer.OrdinalIgnoreCase,"text-v1");
        var presentationBuilder=PresentationConfiguration.CreateBuilder();
        presentationBuilder.For<Configured>().Member(x=>x.Text)
            .Formatter((v,_)=>v.ToUpperInvariant()).DisplayName("Label");
        var presentation=presentationBuilder.Build();
        var options=builder.Build();
        var a=new Configured{Text="a",Hidden=1};
        var b=new Configured{Text="A",Hidden=2};
        var change=Assert.IsType<Modified>(Assert.Single(ReflectionInspection.CompareStructure(a,b,options).Changes));
        Assert.Equal("Hidden",Assert.IsType<Member>(change.Path.LastSegment!).Id);
        var before=ReflectionInspection.Inspect(a,options);
        var after=ReflectionInspection.Inspect(b,options);
        Assert.Equal(change,Assert.Single(before.CompareStructure(after).Changes));
        var group=Assert.IsType<Group>(before);
        var text=Assert.Single(group.Children,c=>c.Segment is Member m&&m.Id=="Text");
        var row=Assert.Single(before.Project()!.Children,c=>c.Origin.Node.Segment is Member {Id:"Text"});
        Assert.Equal("Label",row.GetDisplayName(PresentationContext.Current,presentation));
        Assert.Equal("A",row.GetDisplayValue(PresentationContext.Current,presentation));
        Assert.Equal("text-v1",Assert.IsType<Scalar>(text).Policy.ExplicitId);
    }

    [Fact]
    public void Diff_is_deferred_short_circuiting_and_repeatable()
    {
        var a=new Tracked(1,10);
        var b=new Tracked(2,20);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Tracked>().Member(x=>x.Reads).Ignore();
        var changes=ReflectionInspection.CompareStructure(a,b,builder.Build()).Changes;
        Assert.Equal(0,a.Reads);
        Assert.True(changes.Any());
        Assert.Equal(0,a.Reads);
        Assert.Equal(2,changes.Count());
        Assert.Equal(1,a.Reads);
        Assert.Equal(2,changes.Count());
        Assert.Equal(1,a.Reads);
    }

    [Fact]
    public void Cycles_are_rejected_but_shared_nodes_are_allowed()
    {
        var leaf=new Node{AValue=1};
        var dag=new Node{Left=leaf,Right=leaf};
        Assert.IsType<Group>(ReflectionInspection.Inspect(dag));
        var cycle=new Node{AValue=1};
        cycle.Left=cycle;
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.Inspect(cycle).EnumerateNodes().ToArray());
        // A root-level short circuit is legal; it does not validate unvisited branches.
        Assert.Empty(ReflectionInspection.CompareStructure(cycle,cycle).Changes);
        var other=new Node{AValue=2};
        other.Left=other;
        Assert.True(ReflectionInspection.CompareStructure(cycle,other).HasChanges);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(cycle,other).Changes.ToArray());
    }

    [Fact]
    public void Invalid_schema_and_incoherent_policy_are_rejected_at_call()
    {
        Assert.Throws<NotSupportedException>(()=>ReflectionInspection.CompareStructure(new Empty(),new Empty()).Changes);
        Assert.Throws<NotSupportedException>(()=>ReflectionInspection.CompareStructure(new int[1,1],new int[1,1]).Changes);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<Node>().Equality(EqualityComparer<Node>.Default);
        Assert.Throws<InvalidOperationException>(()=>ReflectionInspection.CompareStructure(new Node(),new Node(),builder.Build()).Changes);
        var emptyBuilder=InspectionConfiguration.CreateBuilder();
        emptyBuilder.For<Base>().Member(x=>x.BaseValue).Ignore();
        Assert.Empty(Assert.IsType<Group>(ReflectionInspection.Inspect(new Base(),emptyBuilder.Build())).Children);
        Assert.Single(Assert.IsType<Group>(ReflectionInspection.Inspect(new UnsupportedMember())).Children);
    }

    [Fact]
    public void Explicit_atomic_decomposition_preserves_typed_domain()
    {
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<SampleStruct>().Atomic();
        var options=builder.Build();
        var a=new SampleStruct(1);
        var b=new SampleStruct(2);
        Assert.Equal(Scalar.Create(PathSegment.Root.Instance,a),ReflectionInspection.Inspect(a,options));
        Assert.Equal(Scalar.Create(PathSegment.Root.Instance,b),Assert.IsType<Modified>(Assert.Single(ReflectionInspection.CompareStructure(a,b,options).Changes)).After);
    }
}
