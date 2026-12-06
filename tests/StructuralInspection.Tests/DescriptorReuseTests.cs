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
        var changes=a.Diff(b).ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Same(changes[0].Path.Peek(),changes[1].Path.Peek());
        Assert.Same(changes[0].Path.RootFirst()[0],changes[1].Path.RootFirst()[0]);
        var tree=Assert.IsType<Group>(a.Inspect());
        Assert.Same(tree.Children[0].Name,changes[0].Path.RootFirst()[0]);
        Assert.Equal(changes,a.Diff(b).ToArray());
    }
}
