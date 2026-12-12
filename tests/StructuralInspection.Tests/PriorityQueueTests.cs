using ValueCollections;
using System.Globalization;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using SegmentKey = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

// Native ValueCollections priority-queue policy support is deferred.
// A caller can present an already dequeue-ordered sequence of explicit rows.
public sealed record PriorityEntry(
    [property:PresentationFormatter(typeof(UnitFormatter))] double Element,
    [property:PresentationFormatter(typeof(KeyFormatter))] int Priority);
[GenerateInspection]
public sealed record PrioritySnapshot(IReadOnlyList<PriorityEntry> Queue);
[GenerateInspection]
public sealed record CustomPrioritySnapshot(IValuePriorityQueue<string,string> Queue);
public sealed record RecordPriorityEntry(Peak Element,int Priority);
[GenerateInspection]
public sealed record RecordPrioritySnapshot(IReadOnlyList<RecordPriorityEntry> Queue);

public sealed class PriorityQueueTests
{
    [Fact]
    public void Explicit_dequeue_order_and_field_formats_are_preserved()
    {
        var a=new PrioritySnapshot([new(1.234567,1),new(2,1),new(3,2)]);
        var b=new PrioritySnapshot([new(1.234568,1),new(2,1),new(4,2)]);
        var tree=Assert.IsType<Group>(Assert.Single(Assert.IsType<Group>(a.Inspect()).Children));
        Assert.Equal(GroupKind.Sequence,tree.Kind);
        var item=Assert.IsType<Group>(tree.Children[0]);
        Assert.Equal("#1",Assert.IsType<Scalar>(item.Children[1]).RenderValue(CultureInfo.InvariantCulture));
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Equal(new Member("Element"),changes[0].Path.LastSegment);
        Assert.Equal(new Index(0),changes[0].Path.ElementAt(1));
        Assert.True(ProjectionPresentation.ChangeDisplay(changes[0],PresentationContext.ForCulture(CultureInfo.InvariantCulture))!.HasDisplayCollision);
        Assert.Equal(a.Inspect(),new PrioritySnapshot(a.Queue.ToArray()).Inspect());
        var changedPriority=new PrioritySnapshot([new(1.234567,1),new(2,1),new(3,3)]);
        Assert.Equal(new Member("Priority"),Assert.Single(a.CompareStructure(changedPriority).Changes).Path.LastSegment);
        Assert.Equal(changes,ReflectionInspection.CompareStructure(a,b).Changes.ToArray());
        Assert.Equal(changes,a.Inspect().CompareStructure(b.Inspect()).Changes.ToArray());
    }

    [Fact]
    public void Erased_queue_does_not_inherit_hidden_native_comparers()
    {
        var p=StringComparer.OrdinalIgnoreCase;
        IReadOnlyCollection<(string Element,string Priority)> a=new ValuePriorityQueue<string,string>([("first","a")],p,p,p);
        IReadOnlyCollection<(string Element,string Priority)> b=new ValuePriorityQueue<string,string>([("FIRST","A")],p,p,p);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<(string Element,string Priority)>().Atomic();
        var options=builder.Build();
        var actual=ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray();
        Assert.Single(actual);
        Assert.Equal(actual,ReflectionInspection.Inspect(a,options).CompareStructure(ReflectionInspection.Inspect(b,options)).Changes.ToArray());
    }

    [Fact]
    public void Record_elements_are_structurally_expanded_and_duplicates_are_legal()
    {
        var a=new RecordPrioritySnapshot([new(new Peak(1,1),0),new(new Peak(1,1),0)]);
        var b=new RecordPrioritySnapshot([new(new Peak(1,1),0),new(new Peak(1,2),0)]);
        var c=Assert.Single(a.CompareStructure(b).Changes);
        Assert.Equal("Area",Assert.IsType<Member>(c.Path.LastSegment).Id);
        Assert.Equal(new Index(1),c.Path.ElementAt(1));
        var added=Assert.Single(a.CompareStructure(new RecordPrioritySnapshot([..b.Queue,new(new Peak(1,2),0)])).Changes.OfType<Added>());
        Assert.Equal(2,added.AfterIndex);
    }
}
