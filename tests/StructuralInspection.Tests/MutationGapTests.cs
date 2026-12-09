using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class MutationGapTests
{
    [Fact]
    public void Tree_diff_rejects_each_null_operand_at_call()
    {
        InspectionNode value=Scalar.Create(PathSegment.Root.Instance,1);
        Assert.Throws<ArgumentNullException>(()=>{_=((InspectionNode)null!).Diff(value);});
        Assert.Throws<ArgumentNullException>(()=>{_=value.Diff(null!);});
    }

    [Fact]
    public void Shared_snapshot_short_circuits_without_comparer_invocation()
    {
        var comparer=new ThrowingComparer();
        var value=Scalar.Create(PathSegment.Root.Instance,1,comparer);
        Assert.Empty(value.Diff(value));
    }

    private sealed class ThrowingComparer : IEqualityComparer<int>
    {
        public bool Equals(int x,int y)=>throw new InvalidOperationException("Must not compare a shared snapshot.");
        public int GetHashCode(int x)=>x;
    }

    [Fact]
    public void Shared_keyed_sequence_short_circuits_before_key_extraction_or_enumeration()
    {
        var source=new[]{1};
        var schema=StructuralInspection.Generated.GeneratedShapes.KeyedSequence<int[],int,int>(
            x=>x,()=>StructuralInspection.Generated.GeneratedSchema<int>.Scalar(null,null,null),
            _=>throw new InvalidOperationException("Must not extract a key from the same snapshot."));
        Assert.Empty(schema.Diff(source,source));
    }

    [Fact]
    public void Keyed_added_and_removed_payloads_use_the_corresponding_operand_projection()
    {
        var before=new Dictionary<int,int>{{1,10}};
        var after=new Dictionary<int,int>{{2,20}};
        var changes=InspectionRuntime.DiffMapV3(BclCollectionPolicies.Instance,before,after,InspectionPath.Root,typeof(Dictionary<int,int>),
            static (x,s)=>Scalar.Create(s,$"before:{x}"),static (x,s)=>Scalar.Create(s,$"after:{x}"),
            static (_,_,_)=>Array.Empty<Change>(),false,null,null,null).ToArray();
        Assert.Collection(changes,
            x=>Assert.Equal(Scalar.Create(Element.Create(1),"before:10"),Assert.IsType<Removed>(x).Before),
            x=>Assert.Equal(Scalar.Create(Element.Create(2),"after:20"),Assert.IsType<Added>(x).After));
    }
}
