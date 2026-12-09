using System.Diagnostics;
using StructuralInspection;

Console.WriteLine("N,Scenario,Operation,Us,Bytes");
foreach (int n in new[]{4096,16384})
foreach (string scenario in new[]{"none","first","reorder","all"})
{
    var before = new Model(Enumerable.Range(0,n).Select(i=>new Item(i,i)).ToArray());
    var after = new Model(Enumerable.Range(0,n).Select(i=>new Item(i,
        scenario=="all" || scenario=="first" && i==0 ? -i-1 : i)).ToArray());
    if (scenario=="reorder") after = new Model(after.Items.Reverse().ToArray());
    var bs=before.Inspect(); var ass=after.Inspect();
    int expected=scenario=="none"?0:scenario=="all"?n:1;
    var diffs=before.Diff(after).ToArray();
    if (diffs.Length!=expected || !diffs.SequenceEqual(bs.Diff(ass)) ||
        !diffs.SequenceEqual(bs.Compare(ass).Changes))
        throw new InvalidOperationException("Comparison disagreement.");
    Measure("Any",()=>before.Diff(after).Any()?1:0,expected==0?0:1);
    Measure("Enumerate",()=>before.Diff(after).Count(),expected);
    Measure("SnapshotDiff",()=>bs.Diff(ass).Count(),expected);
    Measure("Compare",()=>bs.Compare(ass).Changes.Count,expected);

    void Measure(string operation,Func<int> action,int result)
    {
        for(int i=0;i<24;i++) if(action()!=result) throw new InvalidOperationException("Wrong count.");
        int repeats=1;
        while(repeats<4096)
        {
            long t=Stopwatch.GetTimestamp();
            for(int i=0;i<repeats;i++) _=action();
            if(Stopwatch.GetElapsedTime(t).TotalMilliseconds>=20) break;
            repeats*=2;
        }
        var times=new double[5]; var allocs=new double[5];
        for(int j=0;j<5;j++)
        {
            int checksum=0;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            long start=Stopwatch.GetTimestamp();
            for(int i=0;i<repeats;i++) checksum+=action();
            times[j]=Stopwatch.GetElapsedTime(start).TotalMicroseconds/repeats;
            allocs[j]=(GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)repeats;
            if(checksum!=result*repeats) throw new InvalidOperationException("Wrong checksum.");
        }
        Array.Sort(times);Array.Sort(allocs);
        Console.WriteLine(FormattableString.Invariant($"{n},{scenario},{operation},{times[2]:F3},{allocs[2]:F0}"));
    }
}
[GenerateInspection]
public sealed record Model(IReadOnlyList<Item> Items);
public sealed record Item([property: InspectionKey] int Id,int Value);
