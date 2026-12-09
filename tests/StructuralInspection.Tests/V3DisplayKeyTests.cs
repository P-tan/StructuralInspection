using System.Globalization;
using StructuralInspection.V3;
using Xunit;
using Node = StructuralInspection.V3.InspectionNode;
using Segment = StructuralInspection.V3.PathSegment;
using Path = StructuralInspection.V3.InspectionPath;

namespace StructuralInspection.Tests;

public sealed class V3DisplayKeyTests
{
    private static readonly PresentationContext Culture = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
    private sealed record Peak(string? Label);

    [Fact]
    public void Hidden_member_remains_a_display_key_and_never_identifies_a_match()
    {
        Node.Group Item(int key,string? label) => new(Segment.Key.Create(key),GroupKind.Object,
            [Node.Scalar.Create(new Segment.Member("Display","Label",typeof(Peak)),label)],declaredType:typeof(Peak));
        Node.Group List(params Node[] items) => new(Segment.Root.Instance,GroupKind.KeyedSequence,[..items],
            InspectionIdentity.CreateTyped<int>());
        var old = List(Item(1,"same"),Item(2,"same"));
        var current = List(Item(2,"same"),Item(1,null));
        var comparison = old.Compare(current);
        ProjectionRule Rules(ProjectionOrigin o) => o.Node.Segment switch
        {
            Segment.Root => new(DisplayKey:new(DisplayKeyKind.Member,"Display")),
            Segment.Member => new(Ignore:true),
            _ => new()
        };
        var view = ProjectionEngine.Project(comparison,false,Rules,Rules);
        var left = view.Before!.Children;
        var right = view.After!.Children;
        Assert.Equal(new[] {"same","same"}, left.Select(x=>ProjectionPresentation.DisplayKey(x,Culture)).ToArray());
        Assert.Equal(new[] {"same","(null)"},right.Select(x=>ProjectionPresentation.DisplayKey(x,Culture)).ToArray());
        Assert.Same(left[0].Source,right[1].Source);
        Assert.Empty(right[1].Children);
        var missing = right[1] with { DisplayKey = new(DisplayKeyKind.Member,"Missing") };
        Assert.Null(ProjectionPresentation.DisplayKey(missing,Culture));
    }

    [Fact]
    public void Reused_rules_resolve_each_axis_and_each_original_occurrence()
    {
        var member = new Segment.Member("Display","Label",typeof(Peak));
        Node Make(Segment s) => new Node.Group(s,GroupKind.Object,[Node.Scalar.Create(member,"text")],declaredType:typeof(Peak));
        var root = new Node.Group(Segment.Root.Instance,GroupKind.Sequence,[Make(new Segment.Index(0)),Make(new Segment.Index(1))]);
        var at = Path.Root.Append(new Segment.Index(1)).Append(member);
        var empty = ProjectionRules.Empty;
        var options = empty with
        {
            Types = empty.Types.Add(typeof(string),new(Order:7)),
            Members = empty.Members.Add((typeof(Peak),"Label"),new(Ignore:true)),
            Paths = empty.Paths.Add(at,new(Ignore:false))
        };
        var view = ProjectionEngine.Project(root,options.Resolve)!;
        Assert.Empty(view.Children[0].Children);
        var row = Assert.Single(view.Children[1].Children);
        Assert.Equal(at,row.Origin.Path);
        Assert.Equal(7,options.Resolve(row.Origin).Order);
        Assert.Single(ProjectionEngine.Project(root,empty.Resolve)!.Children[0].Children);
    }
}
