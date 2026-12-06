using ValueCollections;
using Xunit;
using System.Globalization;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record PrioritySnapshot(
    [property: InspectionFormatter(typeof(UnitFormatter),Target=InspectionFormatTarget.Element)]
    [property: InspectionFormatter(typeof(KeyFormatter),Target=InspectionFormatTarget.Key)]
    IValuePriorityQueue<double,int> Queue);
[GenerateInspection]
public sealed record CustomPrioritySnapshot(IValuePriorityQueue<string,string> Queue);
[GenerateInspection]
public sealed record RecordPrioritySnapshot(IValuePriorityQueue<Peak,int> Queue);

public sealed class PriorityQueueTests
{
    [Fact]
    public void Positional_dequeue_order_and_formats_are_preserved()
    {
        var a=new PrioritySnapshot(new ValuePriorityQueue<double,int>([(1.234567,1),(2,1),(3,2)]));
        var b=new PrioritySnapshot(new ValuePriorityQueue<double,int>([(1.234568,1),(2,1),(4,2)]));
        var tree=Assert.IsType<Group>(Assert.IsType<Group>(a.Inspect()).Children[0].Value);
        Assert.Equal(GroupKind.PriorityQueue,tree.Kind);
        var item=Assert.IsType<Group>(tree.Children[0].Value);
        Assert.Equal("#1",Assert.IsType<Scalar>(item.Children[1].Value).GetDisplayValue(CultureInfo.InvariantCulture));
        var changes=a.Diff(b).ToArray();Assert.Equal(2,changes.Length);
        Assert.Equal(new Member("Element"),changes[0].Path.Peek());
        Assert.Equal(new StructuralInspection.Index(0),changes[0].Path.RootFirst()[1]);
        Assert.True(changes[0].GetScalarDisplay(CultureInfo.InvariantCulture)!.CustomDisplayCollision);
        Assert.Equal(a.Inspect(),new PrioritySnapshot(new ValuePriorityQueue<double,int>(a.Queue)).Inspect());
        var changedPriority=new PrioritySnapshot(new ValuePriorityQueue<double,int>([(1.234567,1),(2,1),(3,3)]));
        Assert.Equal(new Member("Priority"),Assert.Single(a.Diff(changedPriority)).Path.Peek());
    }

    [Fact]
    public void Custom_policies_and_empty_ordering_changes_are_semantic()
    {
        var p=StringComparer.OrdinalIgnoreCase;
        var a=new CustomPrioritySnapshot(new ValuePriorityQueue<string,string>([("first","a"),("SECOND","A"),("last","b")],p,p,p));
        var b=new CustomPrioritySnapshot(new ValuePriorityQueue<string,string>([("FIRST","A"),("second","a"),("LAST","B")],p,p,p));
        Assert.Empty(a.Diff(b));Assert.Equal(a.Inspect(),b.Inspect());Assert.Equal(a.Inspect().GetHashCode(),b.Inspect().GetHashCode());
        var reverse=Comparer<string>.Create((x,y)=>p.Compare(y,x));
        var left=new CustomPrioritySnapshot(a.Queue.Clear());
        var right=new CustomPrioritySnapshot(new ValuePriorityQueue<string,string>([],reverse,p,p));
        Assert.NotEqual(left.Inspect(),right.Inspect());
        Assert.Equal(ChangeKind.Modified,Assert.Single(left.Diff(right)).Kind);
        var changed=new CustomPrioritySnapshot(new ValuePriorityQueue<string,string>([("first","a"),("changed","A"),("last","b")],p,p,p));
        var c=Assert.Single(a.Diff(changed));Assert.Equal(new Member("Element"),c.Path.Peek());
        Assert.Equal("SECOND",Assert.IsType<Scalar>(c.Before).Value);
    }

    [Fact]
    public void Default_record_elements_are_structurally_expanded_and_duplicates_are_legal()
    {
        var a=new RecordPrioritySnapshot(new ValuePriorityQueue<Peak,int>([(new Peak(1,1),0),(new Peak(1,1),0)]));
        var b=new RecordPrioritySnapshot(new ValuePriorityQueue<Peak,int>([(new Peak(1,1),0),(new Peak(1,2),0)]));
        var c=Assert.Single(a.Diff(b));Assert.EndsWith(".Area",Assert.IsType<Member>(c.Path.Peek()).Id);
        Assert.Equal(new StructuralInspection.Index(1),c.Path.RootFirst()[1]);
        var added=Assert.Single(a.Diff(new RecordPrioritySnapshot(b.Queue.Enqueue(new Peak(1,2),0))).Where(x=>x.Kind==ChangeKind.Added));
        Assert.Equal(2,added.AfterIndex);
    }
}
