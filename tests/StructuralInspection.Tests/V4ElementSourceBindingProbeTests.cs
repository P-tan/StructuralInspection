using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only prototype for augmenting a keyed row from its original typed
// source slot. The mapper must not search the collection again.
public sealed class V4ElementSourceBindingProbeTests
{
    private sealed record Row(string Key,double Area);
    [Fact]
    public void Deferred_extension_uses_original_key_slots_and_one_mapper_per_selected_row()
    {
        Row[] rows=[new("x",2),new("y",3)];
        int keyReads=0,maps=0,baseReads=0;
        var policy=InspectionIdentity.CreateTyped(StringComparer.OrdinalIgnoreCase,"case-v1");
        var keys=new TypedKeySlots<string>(rows.Length,i=>{keyReads++;return rows[i].Key;},
            StringComparer.OrdinalIgnoreCase,policy,null,null);
        var area=new PathSegment.Member("Area");
        var quality=new PathSegment.Member("quality");
        var score=new PathSegment.Member("Score");
        var other=new PathSegment.Member("Other");
        var root=InspectionNode.Group.DeferredKeyed(PathSegment.Root.Instance,GroupKind.KeyedSequence,
            Enumerable.Range(0,keys.Count).Select(keys.KeyAt).ToImmutableArray(),policy,i=>
                InspectionNode.Group.DeferredObject(keys.KeyAt(i),[area,quality],j=>
                {
                    if(j==0){baseReads++;return InspectionNode.Scalar.Create(area,rows[i].Area);}
                    maps++;
                    double value=rows[i].Area*2;
                    return InspectionNode.Group.DeferredObject(quality,[score,other],k=>
                        InspectionNode.Scalar.Create(k==0?score:other,value+k),typeof(double));
                },typeof(Row)),typeof(Row[]),null);
        Assert.Equal(2,keyReads);
        Assert.Equal(0,maps+baseReads);
        int index=root.FindKey("X");
        Assert.Equal(0,index);
        var row=Assert.IsType<InspectionNode.Group>(root.Children[index]);
        var baseNode=row.Children[0];
        Assert.Equal(0,maps);
        var view=Assert.IsType<InspectionNode.Group>(row.Children[1]);
        Assert.Equal(4d,Assert.IsType<InspectionNode.Scalar>(view.Children[0]).Value);
        Assert.Equal(5d,Assert.IsType<InspectionNode.Scalar>(view.Children[1]).Value);
        Assert.Same(view,row.Children[1]);
        Assert.Same(baseNode,row.Children[0]);
        Assert.Equal(1,maps);
        Assert.Equal(1,baseReads);
        Assert.Equal(2,keyReads);
    }
}
