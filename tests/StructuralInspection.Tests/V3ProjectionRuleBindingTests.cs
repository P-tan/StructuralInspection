using Xunit;
using Node = StructuralInspection.InspectionNode;
using Segment = StructuralInspection.PathSegment;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionRuleBindingTests
{
    private sealed class Owner;

    private static Node.Scalar Value(string id, int value, ProjectionOverride? defaults = null)
        => Node.Scalar.Create(new Segment.Member(id,id,typeof(Owner),projectionDefaults:defaults),value);

    private static Node.Group Root(params Node[] children) =>
        new(Segment.Root.Instance,GroupKind.Object,[..children]);

    private static string[] Ids(ProjectedNode root) =>
        root.Children.Select(x=>((Segment.Member)x.Origin.Node.Segment).Id).ToArray();

    [Fact]
    public void Captured_defaults_do_not_change_comparison_and_can_be_disabled()
    {
        var b=Root(Value("Hidden",1,new(Ignore:true)),Value("Last",2),Value("First",3,new(Order:-1)));
        var a=Root(Value("Hidden",4,new(Ignore:true)),Value("Last",2),Value("First",3,new(Order:-1)));
        var plain=Root(Value("Hidden",1),Value("Last",2),Value("First",3));
        Assert.Equal(plain,b);
        Assert.Equal(plain.GetHashCode(),b.GetHashCode());
        Assert.Empty(plain.CompareStructure(b).Changes);

        Assert.Equal(new[]{"First","Last"},Ids(ProjectionEngine.Project(b)!));
        var comparison=b.CompareStructure(a);
        var hidden=ProjectionEngine.Project(comparison,true);
        Assert.Equal(ProjectionVisibility.Hidden,Assert.Single(hidden.Changes).Visibility);
        var settings=ProjectionRules.Empty with { UseDefaults=false };
        var visible=ProjectionEngine.Project(comparison,true,settings.Resolve,settings.Resolve);
        Assert.Equal(new[]{"Hidden"},Ids(visible.After!));
        Assert.Equal(ProjectionVisibility.Visible,Assert.Single(visible.Changes).Visibility);
        Assert.Same(Assert.Single(comparison.Changes),Assert.Single(visible.Changes).Change);
        Assert.Equal(new[]{"Hidden","Last","First"},Ids(ProjectionEngine.Project(b,settings.Resolve)!));
    }

    [Fact]
    public void Axis_specific_overrides_preserve_other_defaults_and_can_clear_order()
    {
        var node=Root(Value("A",1),Value("B",2,new(Ignore:true,Order:-10)),Value("C",3));
        var b=node.Children[1];
        var path=InspectionPath.Root.Append(b.Segment);
        var rules=ProjectionRules.Empty with
        {
            Types=ProjectionRules.Empty.Types.Add(typeof(int),new(Ignore:true)),
            Members=ProjectionRules.Empty.Members
                .Add((typeof(Owner),"A"),new(Ignore:false))
                .Add((typeof(Owner),"B"),new(Ignore:false)),
            Paths=ProjectionRules.Empty.Paths.Add(path,new(ClearOrder:true))
        };
        Assert.Equal(new[]{"A","B"},Ids(ProjectionEngine.Project(node,rules.Resolve)!));
        var preserve=rules with { Paths=ProjectionRules.Empty.Paths };
        Assert.Equal(new[]{"B","A"},Ids(ProjectionEngine.Project(node,preserve.Resolve)!));
        var rehide=rules with { Paths=rules.Paths.SetItem(path,new(Ignore:true)) };
        Assert.Equal(new[]{"A"},Ids(ProjectionEngine.Project(node,rehide.Resolve)!));
    }

    [Fact]
    public void Flatten_defaults_and_explicit_shape_override_are_reusable()
    {
        var segment=new Segment.Member("Nested","Nested",typeof(Owner),
            projectionDefaults:new(Flatten:true,ComposeName:true,Separator:"/"));
        var root=Root(new Node.Group(segment,GroupKind.Object,[Value("Value",7)]));
        var row=Assert.Single(ProjectionEngine.Project(root)!.Children);
        Assert.Equal("Nested/Value",ProjectionPresentation.Name(row,PresentationContext.Current));
        var path=InspectionPath.Root.Append(segment);
        var settings=ProjectionRules.Empty with
        {
            Paths=ProjectionRules.Empty.Paths.Add(path,new(Flatten:false))
        };
        var group=Assert.Single(ProjectionEngine.Project(root,settings.Resolve)!.Children);
        Assert.Equal("Nested",ProjectionPresentation.Name(group,PresentationContext.Current));
        Assert.Equal("Value",ProjectionPresentation.Name(Assert.Single(group.Children),PresentationContext.Current));
        Assert.Same(root.Children[0],group.Origin.Node);
    }
}
