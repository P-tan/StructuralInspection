using Xunit;

namespace StructuralInspection.Tests;

public sealed class DafnyOracleTests
{
    private static IEnumerable<int[]> Permutations(int[] remaining)
    {
        yield return [];
        foreach(var x in remaining)
        foreach(var tail in Permutations(remaining.Where(y=>y!=x).ToArray()))
            yield return [x,..tail];
    }

    [Fact]
    public void Reorder_decision_matches_reference_and_compiled_dafny_vectors_when_supplied()
    {
        var path=Environment.GetEnvironmentVariable("SI_DAFNY_ORACLE");
        var require=Environment.GetEnvironmentVariable("SI_REQUIRE_DAFNY")=="1";
        if(require)Assert.False(string.IsNullOrEmpty(path),"Formal CI must supply compiled Dafny vectors.");
        var vectors=Permutations([0,1,2,3]).ToArray();
        Assert.Equal(65,vectors.Length);
        var expected=vectors.ToDictionary(v=>string.Concat(v),v=>!v.SequenceEqual(v.Order()));
        if(!string.IsNullOrEmpty(path))
        {
            var actual=File.ReadAllLines(path).ToDictionary(line=>line.Split('|')[1],line=>bool.Parse(line.Split('|')[2]));
            Assert.Equal(expected.Count,actual.Count);
            foreach(var pair in expected)Assert.Equal(pair.Value,actual[pair.Key]);
            expected=actual;
        }
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ConformanceItem>().Key(x=>x.Id);
        var options=builder.Build();
        var before=new ConformanceRoot([new(0,10),new(1,20),new(2,30),new(3,40),new(8,80)]);
        foreach(var positions in vectors)
        {
            // A new key is inserted and key 8 removed; neither affects survivor order.
            var after=new ConformanceRoot([new(9,90),..positions.Select(x=>new ConformanceItem(x,x*10+11))]);
            bool reordered=expected[string.Concat(positions)];
            foreach(var changes in new[]{
                before.CompareStructure(after).Changes,
                before.CompareStructure(after,options).Changes,
                ReflectionInspection.CompareStructure(before,after,options).Changes,
                before.Inspect().CompareStructure(after.Inspect()).Changes,
                before.CompareStructure(after).Changes.AsEnumerable(),
                before.CompareStructure(after,options).Changes.AsEnumerable(),
                ReflectionInspection.CompareStructure(before,after,options).Changes.AsEnumerable(),
                before.Inspect().CompareStructure(after.Inspect()).Changes.AsEnumerable()})
            {
                Assert.Equal(reordered,changes.Any(c=>c is Change.Reordered));
            }
        }
    }

    [Fact]
    public void Key_partition_matches_verified_integer_model_and_preserves_both_positions()
    {
        var words=Permutations([0,1,2]).ToArray();
        var oracle = MatchingOracle();
        foreach(var before in words)
        foreach(var after in words)
        {
            string expected=string.Concat(Enumerable.Range(0,3).Select(k=>
                before.Contains(k)?after.Contains(k)?2:1:after.Contains(k)?3:0));
            if(oracle is not null)Assert.Equal(expected,oracle[(string.Concat(before),string.Concat(after))]);
            var b=KeyedIndex<int,int>.Create(before,x=>x,EqualityComparer<int>.Default);
            var a=KeyedIndex<int,int>.Create(after,x=>x,EqualityComparer<int>.Default);
            var matches=b.MatchWith(a).ToArray();
            Assert.Equal(before.Except(after).Concat(after),matches.Select(m=>(m.After??m.Before)!.Value.Key));
            var actual=matches.ToDictionary(m=>(m.After??m.Before)!.Value.Key,
                m=>m.Before is not null?m.After is not null?2:1:3);
            Assert.Equal(expected,string.Concat(Enumerable.Range(0,3).Select(k=>actual.GetValueOrDefault(k))));
            foreach(var m in matches)
            {
                if(m.Before is {} old)Assert.Equal(Array.IndexOf(before,old.Key),old.Position);
                if(m.After is {} current)Assert.Equal(Array.IndexOf(after,current.Key),current.Position);
                if(m.Before is {} l && m.After is {} r)Assert.Equal(l.Key,r.Key);
            }
        }
    }

    private static Dictionary<(string, string), string>? MatchingOracle()
    {
        var path = Environment.GetEnvironmentVariable("SI_DAFNY_MATCHING");
        if (Environment.GetEnvironmentVariable("SI_REQUIRE_DAFNY") == "1")
            Assert.False(string.IsNullOrEmpty(path), "Formal CI must supply matching vectors.");
        if (string.IsNullOrEmpty(path)) return null;
        var oracle = File.ReadAllLines(path).Select(line => line.Split('|'))
            .ToDictionary(parts => (parts[1], parts[2]), parts => parts[3]);
        Assert.Equal(256, oracle.Count);
        return oracle;
    }

    [Fact]
    public void Sparse_position_changes_preserve_indices_values_and_the_same_partition_as_integer_keys()
    {
        // Original positions form a strictly ordered set. The existing Dafny
        // partition covers membership for three positions, not ordering or values.
        var oracle = MatchingOracle();
        const int width = 4;
        var subsets = Enumerable.Range(0, 1 << width).Select(mask =>
            Enumerable.Range(0, width).Where(i => (mask & (1 << i)) != 0).ToArray()).ToArray();
        foreach (var before in subsets)
        foreach (var after in subsets)
        {
            var comparison = Select(before, 10).CompareStructure(Select(after, 20));
            var changes = comparison.Changes.ToArray();
            var positions = before.Union(after).Order().ToArray();
            Assert.Equal(positions.Length, changes.Length);
            Assert.Equal(positions.Length != 0, comparison.HasChanges);
            var partition = new char[width];
            Array.Fill(partition, '0');
            foreach (var (index, change) in positions.Zip(changes))
            {
                Assert.Equal(index, Assert.IsType<PathSegment.Index>(change.Path.LastSegment).Position);
                int? old = before.Contains(index) ? 10 + index : null;
                int? current = after.Contains(index) ? 20 + index : null;
                (int? Before, int? After, char Status) actual = change switch
                {
                    Change.Removed r => (Value(r.Before), null, '1'),
                    Change.Modified m => (Value(m.Before), Value(m.After), '2'),
                    Change.Added a => (null, Value(a.After), '3'),
                    _ => throw new InvalidOperationException("Unexpected positional change.")
                };
                Assert.Equal((old, current), (actual.Before, actual.After));
                partition[index] = actual.Status;
            }
            // Membership is independent of the omitted position. Two overlapping
            // windows cover all four positions with the three-key model.
            if (oracle is null) continue;
            for (int start = 0; start <= width - 3; start++)
            {
                string Keys(int[] side) => string.Concat(side.Where(i => i >= start && i < start + 3)
                    .Select(i => i - start));
                Assert.Equal(oracle[(Keys(before), Keys(after))], new string(partition, start, 3));
            }
        }

        static int Value(InspectionNode node) => Assert.IsType<int>(Assert.IsType<InspectionNode.Scalar>(node).Value);

        static InspectionNode.Group Select(int[] indices, int offset)
        {
            var rows = InspectionNode.Group.DeferredSequence(PathSegment.Root.Instance, width,
                i => InspectionNode.Scalar.Create(new PathSegment.Index(i), offset + i), typeof(int[]));
            return rows.SelectElements(indices, i => rows.Children[i]);
        }
    }

    [Fact]
    public void Reorder_visibility_matches_verified_model_under_asymmetric_filters()
    {
        var path=Environment.GetEnvironmentVariable("SI_DAFNY_VISIBILITY");
        if(Environment.GetEnvironmentVariable("SI_REQUIRE_DAFNY")=="1")
            Assert.False(string.IsNullOrEmpty(path),"Formal CI must supply visibility vectors.");
        var oracle=string.IsNullOrEmpty(path)?null:File.ReadAllLines(path)
            .Select(line=>line.Split('|')).ToDictionary(parts=>(int.Parse(parts[1]),parts[2]),parts=>int.Parse(parts[3]));
        if(oracle is not null)Assert.Equal(81,oracle.Count);
        foreach(int total in new[]{3,4})
        {
            var original=Enumerable.Range(0,total).ToArray();
            foreach(var permutation in Permutations(original).Where(x=>x.Length==total && !x.SequenceEqual(original)))
            {
                var before=new ConformanceRoot(original.Select(x=>new ConformanceItem(x,10)).ToArray());
                var after=new ConformanceRoot(permutation.Select(x=>new ConformanceItem(x,10)).ToArray());
                var comparison=before.CompareStructure(after);
                var reorder=Assert.IsType<Change.Reordered>(Assert.Single(comparison.Changes));
                var leftRoot=comparison.Before.Project()!;
                var rightRoot=comparison.After.Project()!;
                var left=Assert.Single(leftRoot.Children);
                var right=Assert.Single(rightRoot.Children);
                for(int l=0;l<(1<<total);l++)
                for(int r=0;r<(1<<total);r++)
                {
                    var lb=ProjectionConfiguration.CreateBuilder();
                    var rb=ProjectionConfiguration.CreateBuilder();
                    foreach(var row in left.Children)
                    {
                        int key=(int)((PathSegment.Key)row.Origin.Node.Segment).Value!;
                        if((l&(1<<key))==0)lb.At(row.Origin.Path).Ignore();
                    }
                    foreach(var row in right.Children)
                    {
                        int key=(int)((PathSegment.Key)row.Origin.Node.Segment).Value!;
                        if((r&(1<<key))==0)rb.At(row.Origin.Path).Ignore();
                    }
                    var common=permutation.Where(k=>((l&r)&(1<<k))!=0).ToArray();
                    int expected=common.SequenceEqual(common.Order())?0:common.Length==total?2:1;
                    if(oracle is not null)Assert.Equal(expected,oracle[(total,string.Concat(common))]);
                    var projected=comparison.Project(lb.Build(),rb.Build());
                    var entry=Assert.Single(projected.Changes);
                    Assert.Same(reorder,entry.Change);
                    Assert.Equal((ProjectionVisibility)expected,entry.Visibility);
                }
            }
        }
    }
}
