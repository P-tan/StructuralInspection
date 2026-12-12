using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;
namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record DescriptorRoot(IReadOnlyList<Peak> Items, IReadOnlyList<int> Values);

public sealed class DescriptorReuseTests
{
    [Fact]
    public void Member_descriptors_are_shared_without_changing_value_identity()
    {
        var a=new DescriptorRoot([new Peak(1,1),new Peak(2,2)],[1,2]);
        var b=new DescriptorRoot([new Peak(1,3),new Peak(2,4)],[1,2]);
        var changes=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Same(changes[0].Path.LastSegment!,changes[1].Path.LastSegment!);
        Assert.Same(changes[0].Path.ToArray()[0],changes[1].Path.ToArray()[0]);
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.Same(tree.Children[0].Segment,changes[0].Path.ToArray()[0]);
        Assert.Equal(changes,a.CompareStructure(b).Changes.ToArray());
    }
}
