using System.Globalization;
using StructuralInspection;

var left = new Run([new(1,1,"Peak",1.25,Mode.A),new(2,1,"Other",2.5,Mode.B)],
    new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["A"]=7, ["B"]=9 });
var right = new Run([new(2,1,"OTHER",2.5,Mode.B),new(1,1,"PEAK",1.26,Mode.B)],
    new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["a"]=8, ["B"]=9 });
var ja = new PresentationContext(CultureInfo.GetCultureInfo("fr-FR"),CultureInfo.GetCultureInfo("ja-JP"));
var en = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("en-US"));
int passed=0,total=0;
void Check(string name, Func<bool> check)
{
    total++;
    try { if(check()) { passed++; Console.WriteLine($"CHECK {name} PASS"); } else Console.WriteLine($"CHECK {name} FAIL"); }
    catch(Exception ex) { Console.WriteLine($"CHECK {name} FAIL {ex.GetType().Name}"); }
}
Comparison? cmp=null;
ProjectedComparison? full=null,delta=null;
Check("composite_identity", () => {
    cmp=Solution.Compare(left,right);
    var changes=cmp.Changes;
    return changes.Count()==4 && changes.OfType<Change.Reordered>().Count()==1 &&
        changes.OfType<Change.Modified>().Count()==3 &&
        changes.All(c=>c.Path.LastSegment is not PathSegment.Member { Id:"Label" }) &&
        changes.OfType<Change.Modified>().Any(c=>c.Before is InspectionNode.Scalar { Value:1.25d } &&
            c.After is InspectionNode.Scalar { Value:1.26d } && c.Path.Any(s=>s is PathSegment.Key { Value: ValueTuple<int,int> k } && k==(1,1)));
});
Check("map_identity",()=>cmp!.Changes.OfType<Change.Modified>().Any(c=>
    c.Before is InspectionNode.Scalar { Segment:PathSegment.Key { Value:"A" }, Value:7 } &&
    c.After is InspectionNode.Scalar { Segment:PathSegment.Key { Value:"a" }, Value:8 }));
Check("projection_reuse",()=>{
    full=Solution.Project(cmp!,false); delta=Solution.Project(cmp!,true);
    return full.Changes.Count==4 && delta.Changes.Count==4 &&
        full.Changes.All(x=>cmp!.Changes.Any(c=>ReferenceEquals(c,x.Change))) &&
        delta.Changes.All(x=>cmp!.Changes.Any(c=>ReferenceEquals(c,x.Change)));
});
ProjectedNode ReadingRow(ProjectedNode root) => root.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member { Id:"Readings" })
    .Children.Single(x=>x.Origin.Node.Segment is PathSegment.Key { Value:ValueTuple<int,int> k } && k==(1,1));
ProjectedNode Member(ProjectedNode root,string id)=>ReadingRow(root).Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member m && m.Id==id);
ProjectedNode[] Cells(string key)=>full!.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Values"})
    .Children.Select(x=>x.Children.ToArray()).Single(c=>c.Length==2 && Solution.Value(c[0],en)=="key:"+key);
Check("localized_names",()=>Solution.Name(Member(full!.After!,"Area"),ja)=="面積" &&
    Solution.Name(Member(full.After!,"Area"),en)=="Area" &&
    Solution.Name(Member(full.After!,"Label"),ja)=="ラベル" &&
    Solution.Name(Member(full.After!,"Label"),en)=="Label");
Check("localized_enum",()=>Solution.Value(Member(full!.Before!,"Mode"),ja)=="モードA" &&
    Solution.Value(Member(full.After!,"Mode"),ja)=="Mode B" &&
    Solution.Value(Member(full.Before!,"Mode"),en)=="Mode A");
Check("culture_and_precision",()=>Solution.Value(Member(full!.After!,"Area"),ja)=="1,26 mg/L" &&
    Solution.Value(Member(full.After!,"Area"),en)=="1.26 mg/L" &&
    Member(full.After!,"Area").Origin.Node is InspectionNode.Scalar {Value:1.26d});
Check("independent_formatters",()=>Solution.Value(Cells("a")[0],en)=="key:a" &&
    Solution.Value(Cells("a")[1],en)=="008" &&
    Solution.Value(Cells("B")[1],en)=="009");
Check("path_override",()=>{
    var cells=Cells("a"); var options=Solution.OverrideMapValue(cells[1]);
    return Solution.Value(cells[0],en,options)=="key:a" &&
        Solution.Value(cells[1],en,options)=="0008" &&
        Solution.Value(Cells("B")[1],en,options)=="009" &&
        Solution.Value(cells[1],en)=="008";
});
#if !NATIVE_AOT_PROBE
Check("declarative_contract",()=>Attribute.IsDefined(typeof(Run),typeof(GenerateInspectionAttribute)) &&
    Attribute.IsDefined(typeof(Reading),typeof(PresentationResourceAttribute)) &&
    Attribute.IsDefined(typeof(Mode),typeof(PresentationResourceAttribute)) &&
    Attribute.IsDefined(typeof(Reading).GetProperty(nameof(Reading.Label))!,typeof(PresentationResourceKeyAttribute)) &&
    (Attribute.IsDefined(typeof(Reading).GetProperty(nameof(Reading.Area))!,typeof(System.ComponentModel.DataAnnotations.DisplayFormatAttribute)) ||
     Attribute.IsDefined(typeof(Reading).GetProperty(nameof(Reading.Area))!,typeof(PresentationFormatterAttribute))) &&
    typeof(Run).GetProperty(nameof(Run.Values))!.GetCustomAttributes(typeof(PresentationFormatterAttribute),false).Length==2);
#endif
Console.WriteLine($"SCORE {passed}/{total}");
return passed==total?0:1;
