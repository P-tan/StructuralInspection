using Xunit;

namespace StructuralInspection.Tests;

public sealed class V3ProjectionOptionsTests
{
    [Fact]
    public void Builder_snapshots_are_independent_and_each_scope_overrides_only_its_axis()
    {
        var snapshot=new V3AttributeMethod(1,new(254,4),[new(7,10)],3).Inspect();
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<int>().Ignore();
        builder.For<V3AttributeMethod>().Member(x=>x.InternalId).Include();
        builder.For<V3AttributeMethod>().Member(x=>x.Priority).Include().Order(null);
        var first=builder.Build();
        var detector=snapshot.GetChildren().Single(x=>x.Segment is PathSegment.Member {Id:"Detector"});
        var path=InspectionPath.Root.Append(detector.Segment);
        builder.At(path).Flatten(false);
        var second=builder.Build();
        var root=ProjectionEngine.Project(snapshot,first.Rules.Resolve)!;
        var nested=ProjectionEngine.Project(snapshot,second.Rules.Resolve)!;
        // Both nested scalar members are hidden by the int type rule.
        // An empty group is retained even with flatten enabled.
        var detectorRow=Assert.Single(nested.Children,x=>x.Origin.Path==path);
        Assert.Empty(detectorRow.Children);
        Assert.Contains(root.Children,x=>x.Origin.Node.Segment is PathSegment.Member {Id:"InternalId"});
        Assert.Contains(root.Children,x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Priority"});
        Assert.True(first.Rules.Resolve(new(detector,path,null)).Flatten);
        Assert.False(second.Rules.Resolve(new(detector,path,null)).Flatten);
        builder.UseDefaults(false);
        Assert.True(first.Rules.UseDefaults);
        Assert.False(builder.Build().Rules.UseDefaults);
    }

    [Fact]
    public void Equal_repeated_rules_are_idempotent_and_conflicting_axes_are_rejected()
    {
        var builder=ProjectionConfiguration.CreateBuilder();
        var scope=builder.For<V3AttributeMethod>().Member(x=>x.Detector);
        scope.Flatten(composeName:true,separator:"/").Flatten(composeName:true,separator:"/");
        scope.Order(null).Order(null);
        Assert.Throws<InvalidOperationException>(()=>scope.Flatten(false));
        Assert.Throws<InvalidOperationException>(()=>scope.Order(1));
        var path=builder.At(InspectionPath.Root);
        path.DisplayKey(DisplayKeyKind.SourceIndex);
        Assert.Throws<InvalidOperationException>(()=>path.ResetDisplayKey());
        Assert.Throws<ArgumentException>(()=>path.DisplayKey(DisplayKeyKind.Member));
        Assert.Throws<ArgumentException>(()=>path.DisplayKey(DisplayKeyKind.Identity,"ID"));
        Assert.Throws<ArgumentException>(()=>builder.For<V3AttributeMethod>().Member(x=>x.Priority+1));
    }

    [Fact]
    public void Reusable_options_can_restore_hidden_changes_and_use_original_paths()
    {
        var before=new V3AttributeMethod(1,null,[new(7,10)],3);
        var after=new V3AttributeMethod(2,new(254,4),[new(7,11)],3);
        var comparison=before.CompareStructure(after);
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<V3AttributeMethod>().Member(x=>x.InternalId).Include();
        builder.For<V3AttributeMethod>().Member(x=>x.Peaks).OriginalShape().DisplayKey(DisplayKeyKind.Identity);
        var options=builder.Build();
        var view=ProjectionEngine.Project(comparison,true,options.Rules.Resolve,options.Rules.Resolve);
        Assert.Equal(ProjectionVisibility.Visible,Assert.Single(view.Changes,x=>x.Change.Path.LastSegment is PathSegment.Member {Id:"InternalId"}).Visibility);
        Assert.Equal(ProjectionShape.Original,Assert.Single(view.After!.Children,x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"}).Shape);
        Assert.Equal(comparison.Changes.ToArray(),view.Changes.Select(x=>x.Change).ToArray());
    }
}
