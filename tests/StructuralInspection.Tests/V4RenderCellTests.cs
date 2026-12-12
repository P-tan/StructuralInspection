using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4RenderCellTests
{
    private static readonly PresentationContext Context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
    private static InspectionNode.Scalar Scalar<T>(string id,T value)=>InspectionNode.Scalar.Create(new PathSegment.Member(id),value);
    private static InspectionNode.Group Root(params InspectionNode[] children)
        =>new(PathSegment.Root.Instance,GroupKind.Object,[..children]);

    [Fact]
    public void Null_empty_value_and_group_states_do_not_depend_on_display_text()
    {
        var view=Root(Scalar<string?>("Null",null),Scalar("Empty",""),Scalar("Text","Missing"),
            new InspectionNode.Group(new PathSegment.Member("EmptyGroup"),GroupKind.Object,[])).Project()!;
        var config=PresentationConfiguration.CreateBuilder();
        config.For<string?>().Formatter((_,_)=>"Missing");
        var rules=config.Build();
        var cells=view.Children.Select(n=>RenderCell.From(n,n.Origin.Node,Context,rules)).ToArray();
        Assert.Equal(new RenderCell(RenderCellKind.Null,"Missing"),cells[0]);
        Assert.Equal(new RenderCell(RenderCellKind.EmptyString,"Missing"),cells[1]);
        Assert.Equal(new RenderCell(RenderCellKind.Value,"Missing"),cells[2]);
        Assert.Equal(new RenderCell(RenderCellKind.EmptyGroup,null),cells[3]);
        Assert.Equal(new RenderCell(RenderCellKind.Group,null),RenderCell.From(view,view.Origin.Node,Context,rules));
    }

    [Fact]
    public void Hidden_side_is_not_missing_and_never_formats_hidden_value()
    {
        var view=new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02));
        var projection=ProjectionConfiguration.CreateBuilder();
        projection.For<V3PresentationSample>().Member(x=>x.Signal).Ignore();
        var row=Assert.Single(view.Project(projection.Build(),null).EnumerateRows(),r=>r.AfterDepth==1);
        int calls=0;
        var config=PresentationConfiguration.CreateBuilder();
        config.For<double>().Formatter((_,_)=>{calls++;return "same";});
        var rules=config.Build();
        var pair=RenderCellPair.From(row,Context,rules,rules);
        Assert.Equal(new RenderCell(RenderCellKind.NotProjected,null),pair.Before);
        Assert.Equal(new RenderCell(RenderCellKind.Value,"same"),pair.After);
        Assert.False(pair.HasDisplayCollision);
        Assert.Equal(1,calls);
        var added=Assert.Single(Root().CompareStructure(Root(Scalar("A",2))).Project().EnumerateRows(),
            r=>r.AfterDepth==1);
        Assert.Equal(RenderCellKind.Missing,RenderCellPair.From(added,Context).Before.Kind);
    }

    [Fact]
    public void Modified_scalar_collision_uses_each_visible_formatter_once()
    {
        var row=Assert.Single(new V3PresentationSample(1.01).CompareStructure(new V3PresentationSample(1.02))
            .Project().EnumerateRows(),r=>r.AfterDepth==1);
        int left=0,right=0;
        var before=PresentationConfiguration.CreateBuilder();
        before.For<double>().Formatter((_,_)=>{left++;return "1";});
        var after=PresentationConfiguration.CreateBuilder();
        after.For<double>().Formatter((_,_)=>{right++;return "1";});
        var pair=RenderCellPair.From(row,Context,before.Build(),after.Build());
        Assert.True(pair.HasDisplayCollision);
        Assert.Equal("1",pair.Before.Text);
        Assert.Equal("1",pair.After.Text);
        Assert.Equal(1,left);
        Assert.Equal(1,right);
    }

    [Fact]
    public void Map_entry_is_group_and_key_is_not_its_scalar_payload()
    {
        var model=new V3PresentationCollections(new Dictionary<string,int>{{"A",1}},[],[]);
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationCollections>().Member(x=>x.Map).AsEntries();
        var rows=model.Inspect().Project(builder.Build())!.EnumerateRows().Select(r=>r.Node).ToArray();
        var entry=Assert.Single(rows,n=>n.Role==ProjectionRole.MapEntry);
        var key=Assert.Single(rows,n=>n.Role==ProjectionRole.MapKey);
        Assert.Equal(RenderCellKind.Group,RenderCell.From(entry,entry.Origin.Node,Context).Kind);
        Assert.Equal(new RenderCell(RenderCellKind.Value,"A"),RenderCell.From(key,key.Origin.Node,Context));
    }
}
