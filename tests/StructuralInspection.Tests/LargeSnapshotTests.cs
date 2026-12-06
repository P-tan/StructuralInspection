using ValueCollections;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record DeepNode(int Value, DeepNode? Next);

[GenerateInspection]
public sealed record LargeSnapshot(IReadOnlyList<int> Values, IReadOnlyList<Peak> Peaks,
    IReadOnlyDictionary<int,int> Map, IReadOnlySet<int> Set);

public sealed class LargeSnapshotTests
{
    private static DeepNode MakeChain(int depth,int leaf)
    {
        DeepNode node=new(leaf,null);
        for(int i=depth-2;i>=0;i--)node=new(i,node);
        return node;
    }

    [Theory]
    [InlineData(32)]
    [InlineData(256)]
    public void Independently_built_deep_snapshots_have_equal_trees_and_precise_leaf_diff(int depth)
    {
        var a=MakeChain(depth,-1);
        var b=MakeChain(depth,-1);
        var c=MakeChain(depth,-2);
        Assert.Empty(a.Diff(b));
        var x=a.Inspect();var y=b.Inspect();
        Assert.Equal(x,y);Assert.Equal(x.GetHashCode(),y.GetHashCode());
        var change=Assert.Single(a.Diff(c));
        Assert.Equal(ChangeKind.Modified,change.Kind);
        Assert.Equal(depth,change.Path.Count);
        var root=change.Path.RootFirst();
        for(int i=0;i<depth-1;i++)Assert.EndsWith(".Next",Assert.IsType<Member>(root[i]).Id);
        Assert.EndsWith(".Value",Assert.IsType<Member>(root[^1]).Id);
        Assert.Equal(-1,Assert.IsType<Scalar>(change.Before).Value);
        Assert.Equal(-2,Assert.IsType<Scalar>(change.After).Value);
        Assert.Equal(change,Assert.Single(b.Diff(MakeChain(depth,-2))));
        Assert.NotEqual(x,c.Inspect());
    }

    [Theory]
    [InlineData(19)]
    [InlineData(127)]
    [InlineData(2026)]
    public void Large_randomized_diff_matches_independent_reference_model(int seed)
    {
        const int n=4096;
        var r=new Random(seed);
        var beforeValues=Enumerable.Range(0,n).Select(_=>r.Next(1000)).ToArray();
        var afterValues=beforeValues.Take(n-17).Select((v,i)=>i%7==0?v+1:v).ToArray();
        var beforePeaks=Enumerable.Range(0,n).Select(i=>new Peak(i,i)).ToArray();
        var afterPeaks=beforePeaks.Where(p=>p.Id%11!=0)
            .Select(p=>p.Id%13==0?p with {Area=p.Area+0.125}:p)
            .Concat(Enumerable.Range(n,47).Select(i=>new Peak(i,i))).OrderBy(_=>r.Next()).ToArray();
        var bm=beforePeaks.ToDictionary(p=>p.Id,p=>(int)p.Area);
        var am=afterPeaks.ToDictionary(p=>p.Id,p=>(int)p.Area+ (p.Id%17==0?1:0));
        var bs=beforePeaks.Select(p=>p.Id).Where(i=>i%3==0).ToHashSet();
        var ass=afterPeaks.Select(p=>p.Id).Where(i=>i%5==0).ToHashSet();
        var a=new LargeSnapshot(beforeValues,beforePeaks,bm,bs);
        var b=new LargeSnapshot(afterValues,afterPeaks,am,ass);

        // A reference model intentionally uses simple LINQ and dictionaries,
        // not the implementation's indexing/reordering helpers.
        var expected=new Dictionary<(string Member,ChangeKind Kind,int Id), (object? Before,object? After)>();
        for(int i=0;i<Math.Max(beforeValues.Length,afterValues.Length);i++)
        {
            if(i>=beforeValues.Length)expected.Add(("Values",ChangeKind.Added,i),(null,afterValues[i]));
            else if(i>=afterValues.Length)expected.Add(("Values",ChangeKind.Removed,i),(beforeValues[i],null));
            else if(beforeValues[i]!=afterValues[i])expected.Add(("Values",ChangeKind.Modified,i),(beforeValues[i],afterValues[i]));
        }
        var bp=beforePeaks.ToDictionary(p=>p.Id);
        var ap=afterPeaks.ToDictionary(p=>p.Id);
        foreach(var id in bp.Keys.Union(ap.Keys))
        {
            if(!bp.TryGetValue(id,out var old))expected.Add(("Peaks",ChangeKind.Added,id),(null,ap[id].Area));
            else if(!ap.TryGetValue(id,out var next))expected.Add(("Peaks",ChangeKind.Removed,id),(old.Area,null));
            else if(old.Area!=next.Area)expected.Add(("Peaks",ChangeKind.Modified,id),(old.Area,next.Area));
        }
        foreach(var id in bm.Keys.Union(am.Keys))
        {
            if(!bm.TryGetValue(id,out var old))expected.Add(("Map",ChangeKind.Added,id),(null,am[id]));
            else if(!am.TryGetValue(id,out var next))expected.Add(("Map",ChangeKind.Removed,id),(old,null));
            else if(old!=next)expected.Add(("Map",ChangeKind.Modified,id),(old,next));
        }
        foreach(var id in bs.Except(ass))expected.Add(("Set",ChangeKind.Removed,id),(id,null));
        foreach(var id in ass.Except(bs))expected.Add(("Set",ChangeKind.Added,id),(null,id));

        var changes=a.Diff(b).ToArray();
        Assert.Equal(expected.Count+1,changes.Length);
        Assert.True(a.Diff(b).Any());
        var reorder=Assert.Single(changes.Where(x=>x.Kind==ChangeKind.Reordered));
        Assert.EndsWith(".Peaks",Assert.IsType<Member>(reorder.Path.Peek()).Id);
        int[] ReorderKeys(ValueTree? tree)=>Assert.IsType<Group>(tree).Children.Select(x=>Assert.IsType<int>(Assert.IsType<Scalar>(x.Value).Value)).ToArray();
        Assert.Equal(beforePeaks.Where(p=>ap.ContainsKey(p.Id)).Select(p=>p.Id),ReorderKeys(reorder.Before));
        Assert.Equal(afterPeaks.Where(p=>bp.ContainsKey(p.Id)).Select(p=>p.Id),ReorderKeys(reorder.After));

        foreach(var c in changes.Where(x=>x.Kind!=ChangeKind.Reordered))
        {
            var path=c.Path.RootFirst();
            var name=Assert.IsType<Member>(path[0]).Id.Split('.').Last();
            var id=path[1] switch {Element e=>Assert.IsType<int>(e.Key),StructuralInspection.Index i=>i.Position,_=>throw new InvalidOperationException()};
            Assert.True(expected.Remove((name,c.Kind,id),out var pair));
            object? Read(ValueTree? value)
            {
                if(value is null)return null;
                if(value is Scalar scalar)return scalar.Value;
                var group=Assert.IsType<Group>(value);
                return Assert.IsType<Scalar>(group.Children.Single(x=>Assert.IsType<Member>(x.Name).Id.EndsWith(".Area")).Value).Value;
            }
            Assert.Equal(pair.Before,Read(c.Before));Assert.Equal(pair.After,Read(c.After));
            if(c.Kind==ChangeKind.Added)Assert.Null(c.Before);
            if(c.Kind==ChangeKind.Removed)Assert.Null(c.After);
        }
        Assert.Empty(expected);

        var clone=new LargeSnapshot(beforeValues.ToArray(),beforePeaks.Select(p=>p with {}).ToArray(),
            bm.Reverse().ToDictionary(p=>p.Key,p=>p.Value),bs.Reverse().ToHashSet());
        Assert.Empty(a.Diff(clone));
        Assert.Equal(a.Inspect(),clone.Inspect());
        Assert.Equal(a.Inspect().GetHashCode(),clone.Inspect().GetHashCode());
        var equivalent=clone.Diff(b).ToArray();
        Assert.Equal(changes.Length,equivalent.Length);
        Assert.True(changes.ToHashSet().SetEquals(equivalent));
    }
}
