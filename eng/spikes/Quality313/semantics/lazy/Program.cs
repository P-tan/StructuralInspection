using StructuralInspection;
using System.Globalization;
foreach(var cat in new[]{Doc.CreateFieldCatalog(), ReflectionInspection.CreateFieldCatalog<Doc>(new("demo"))}){
  var rows=new FieldReference(cat.Id,new("auto:m:Rows"));
  var selected=cat.Prepare(new FieldSelection(new FieldReference(cat.Id,new("auto:m:Rows/e/m:Z")),ElementSelector.All(rows)));
  foreach(int n in new[]{0,1,63,64,65,127,128,129}){
    var before=new Seq(0,n);
    var after=new Seq(1,-1);
    var comparison=selected.CompareStructure(new(before),new(after));
    if(before.Reads.Sum()!=0||after.Reads.Sum()!=0) throw new Exception("premature read");
    if(n>0&&(!comparison.HasChanges||before.Reads.Sum()!=1||after.Reads.Sum()!=1)) throw new Exception("too many reads");
    void Check(Action probe){
       try{ probe(); throw new Exception("no error"); }
       catch(InvalidOperationException ex) when(ReferenceEquals(ex,before.error)){}
    }
    Parallel.For(0,6,i=>{
      if(i%3==0) Check(()=>comparison.Changes.ToArray());
      if(i%3==1) Check(()=>comparison.Project());
      if(i%3==2) Check(()=>comparison.Project(changesOnly:false));
    });
    if(before.Reads.Take(n+1).Any(i=>i!=1)||before.Reads.Skip(n+1).Any(i=>i!=0)||after.Reads.Take(n).Any(i=>i!=1)||after.Reads.Skip(n).Any(i=>i!=0))throw new Exception($"bad reads n={n}");
  }
}
Console.WriteLine("OK lazy, exception identity and concurrency");
[GenerateFieldCatalog("demo")] public partial record Doc(IReadOnlyList<Row> Rows);
public class Row(int z){public int A=>throw new Exception("unexpected");public int Z=>z;}
public class Seq(int offset,int broken):IReadOnlyList<Row>{
  public InvalidOperationException error=new();
  public int[] Reads=new int[130];
  public int Count=>130;
  public Row this[int index]{get{Interlocked.Increment(ref Reads[index]);return index==broken?throw error:new Row(index+offset);}}
  public IEnumerator<Row> GetEnumerator()=>throw new Exception("enumerator");
  System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
}
