using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;
using ValueCollections;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record NullableSequenceRoot(IReadOnlyCollection<double>? Values);

public sealed class DeferredCollectionDispatchTests
{
    private sealed class Probe : IReadOnlyCollection<double>
    {
        public int Reads{get;private set;}
        public int Count=>2;
        public IEnumerator<double> GetEnumerator()
        {Reads++;yield return 1;Reads++;yield return 2;}
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    [Fact]
    public void Null_transitions_do_not_read_snapshots_until_enumeration()
    {
        var probe=new Probe();var a=new NullableSequenceRoot(null);var b=new NullableSequenceRoot(probe);
        var changes=a.CompareStructure(b).Changes;Assert.Equal(0,probe.Reads);
        var c=Assert.IsType<Modified>(Assert.Single(changes));Assert.Equal(2,probe.Reads);
        Assert.Null(Assert.IsType<Scalar>(c.Before).Value);Assert.IsType<Group>(c.After);
        var reverse=b.CompareStructure(a).Changes;Assert.Equal(2,probe.Reads);Assert.Single(reverse);Assert.Equal(4,probe.Reads);
    }

    [Fact]
    public void Default_array_path_preserves_nan_signed_zero_and_adjacent_values()
    {
        var a=new NullableSequenceRoot(new[]{double.NaN,-0.0,1.0,5.0});
        var b=new NullableSequenceRoot(new[]{double.NaN,0.0,Math.BitIncrement(1.0)});
        var changes=a.CompareStructure(b).Changes.ToArray();Assert.Equal(2,changes.Length);
        Assert.Equal(new StructuralInspection.PathSegment.Index(2),changes[0].Path.LastSegment!);
        Assert.Equal(Math.BitIncrement(1.0),Assert.IsType<Scalar>(Assert.IsType<Modified>(changes[0]).After).Value);
        Assert.Equal(3,Assert.IsType<Removed>(changes[1]).BeforeIndex);
    }
}
