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
        var builder=InspectionOptions.CreateBuilder();
        builder.For<ConformanceItem>().Key(x=>x.Id);
        var options=builder.Build();
        var before=new ConformanceRoot([new(0,10),new(1,20),new(2,30),new(3,40),new(8,80)]);
        foreach(var positions in vectors)
        {
            // A new key is inserted and key 8 removed; neither affects survivor order.
            var after=new ConformanceRoot([new(9,90),..positions.Select(x=>new ConformanceItem(x,x*10+11))]);
            bool reordered=expected[string.Concat(positions)];
            foreach(var changes in new[]{
                before.Diff(after),
                before.Diff(after,options),
                ReflectionInspection.Diff(before,after,options),
                before.Inspect().Diff(after.Inspect()),
                before.Compare(after).Changes.AsEnumerable(),
                before.Compare(after,options).Changes.AsEnumerable(),
                ReflectionInspection.Compare(before,after,options).Changes.AsEnumerable(),
                before.Inspect().Compare(after.Inspect()).Changes.AsEnumerable()})
            {
                Assert.Equal(reordered,changes.Any(c=>c is Change.Reordered));
            }
        }
    }
}
