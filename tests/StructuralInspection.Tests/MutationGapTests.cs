using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class MutationGapTests
{
    [Fact]
    public void Tree_diff_rejects_each_null_operand_at_call()
    {
        ValueTree value=Scalar.Create(1);
        Assert.Equal("before",Assert.Throws<ArgumentNullException>(()=>{_=ValueTreeInspection.Diff(null!,value);}).ParamName);
        Assert.Equal("after",Assert.Throws<ArgumentNullException>(()=>{_=ValueTreeInspection.Diff(value,null!);}).ParamName);
    }

    [Fact]
    public void Shared_keyed_sequence_short_circuits_before_key_extraction_or_enumeration()
    {
        var source=Enumerable.Range(0,1).Select<int,int>(_=>throw new InvalidOperationException("Must not enumerate the same snapshot."));
        var changes=InspectionRuntime.DiffKeyed(source,source,
            static x=>x,ValueStack<PathSegment>.Empty,static x=>Scalar.Create(x),
            static (_,_,_)=>Array.Empty<Change>(),true,null);
        Assert.Empty(changes);
    }

    [Fact]
    public void Keyed_added_and_removed_payloads_use_the_corresponding_operand_projection()
    {
        var before=new Dictionary<int,int>{{1,10}};
        var after=new Dictionary<int,int>{{2,20}};
        var changes=InspectionRuntime.DiffMap(before,after,ValueStack<PathSegment>.Empty,
            static x=>Scalar.Create($"before:{x}"),static (_,_,_)=>Array.Empty<Change>(),
            false,null,null,static x=>Scalar.Create($"after:{x}")).ToArray();
        Assert.Collection(changes,
            x=>Assert.Equal(Scalar.Create("before:10"),Assert.IsType<Removed>(x).Before),
            x=>Assert.Equal(Scalar.Create("after:20"),Assert.IsType<Added>(x).After));
    }
}
