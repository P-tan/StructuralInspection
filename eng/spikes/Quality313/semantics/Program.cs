using StructuralInspection;
using System.Globalization;
var scope = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var permutations = new[]{"","0","1","2","01","02","10","12","20","21","012","021","102","120","201","210"};
int count=0;
foreach(var cat in new[]{Doc.CreateFieldCatalog(), ReflectionInspection.CreateFieldCatalog<Doc>(new("demo"))}){
    var rows=new FieldReference(cat.Id,new("auto:m:Rows"));
    FieldSelection All(string member)=>new(new FieldReference(cat.Id,new("auto:m:Rows/e/m:"+member)),ElementSelector.All(rows));
    var regular=cat.WithComparer(All("Z").Reference,EqualityComparer<int>.Default);
    foreach(var ids in new[]{"A","Z","Id","Id A","A Z","Z Id","Z A Id"}){
        var selections=ids.Split(' ').Select(All).ToArray();
        var opt=cat.Prepare(selections);
        var slow=regular.Prepare(selections);
        foreach(var before in permutations)
        foreach(var after in permutations){
            Doc Make(string s,int offset)=>new(s.Select((c,i)=>new Row(c-'0', i+(c=='2'?offset:0),c=='0'?null:$" \r\n <>&_[]\\|*{i} ")).ToArray());
            var b=Make(before,0);var a=Make(after,1);
            var x=opt.CompareStructure(b,a);var y=slow.CompareStructure(b,a);
            if(count%2==0 && x.HasChanges!=y.HasChanges)throw new Exception("HasChanges");
            foreach(var sparse in new[]{true,false}){
                var px=x.Project(changesOnly:sparse);var py=y.Project(changesOnly:sparse);
                if(!x.Changes.SequenceEqual(y.Changes)||!px.Changes.SequenceEqual(py.Changes))throw new Exception("Different changes: "+ids+" "+before+"->"+after);
                var order=count%2==0?ComparisonRowOrder.After:ComparisonRowOrder.Before;
                var render=new RenderConfiguration{ChangedSubtrees=new SubtreeExpansion.Expanded(),RowOrder=order,Layout=(count%3) switch {0=>new RenderLayout.Tree(),1=>new RenderLayout.Grouped{Depth=1},_=>new RenderLayout.Flat()}};
                if(px.RenderHtml(scope,render)!=py.RenderHtml(scope,render)||px.RenderMarkdown(scope,render)!=py.RenderMarkdown(scope,render))throw new Exception("Render");
                foreach(var side in new[]{ComparisonRowOrder.After,ComparisonRowOrder.Before}){
                    var first=side==ComparisonRowOrder.After?px.After:px.Before;
                    var second=side==ComparisonRowOrder.After?px.Before:px.After;
                    var p=first!.EnumerateRows().Select(r=>r.Node).ToList();
                    var q=second!.EnumerateRows().Select(r=>r.Node).ToList();
                    var aligned=px.EnumerateRows(side).Select(r=>side==ComparisonRowOrder.After?(r.After,r.Before):(r.Before,r.After)).ToList();
                    var expected=new List<(ProjectedNode?,ProjectedNode?)>();
                    expected.AddRange(p.Select(n=>((ProjectedNode?)n,q.Find(r=>r.Source==n.Source&&n.Role==r.Role))));
                    for(int i=q.Count-1;i>=0;i--){
                        if(expected.Any(t=>t.Item2==q[i])) continue;
                        int insert=i+1==q.Count?expected.Count:expected.FindIndex(t=>t.Item2==q[i+1]);
                        expected.Insert(insert,(null,q[i]));
                    }
                    if(!aligned.SequenceEqual(expected))throw new Exception("Alignment");
                }
            }
            count++;
        }
    }
}
Console.WriteLine("OK pairs="+count);
[GenerateFieldCatalog("demo")]
public sealed partial record Doc(IReadOnlyList<Row> Rows);
public sealed record Row([property:InspectionKey]int Id,int Z,string? A);
