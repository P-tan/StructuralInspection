using System.Globalization;
using StructuralInspection;

var left = new Method(10, 100, new Detector(254), [new(1,1.23441),new(2,2),new(3,3)]);
var right = new Method(11, 200, new Detector(260), [new(2,2),new(1,1.23442),new(4,4)]);
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var passed = 0;
var total = 0;
void Check(string name, Func<bool> test)
{
    total++;
    try
    {
        var ok = test();
        if (ok) passed++;
        Console.WriteLine($"CHECK {name} {(ok ? "PASS" : "FAIL")}");
    }
    catch (Exception ex) { Console.WriteLine($"CHECK {name} FAIL {ex.GetType().Name}"); }
}
Check("presence_and_cache", () => Solution.HasChanges(left,right) &&
    !Solution.HasChanges(left,left with { CacheRevision = 999 }) &&
    !Solution.HasChanges(left,left));
Comparison? comparison = null;
Check("comparison", () => {
    comparison = Solution.Compare(left,right);
    var changes = comparison.Changes;
    return changes.Count() == 6 &&
        changes.OfType<Change.Added>().Count() == 1 &&
        changes.OfType<Change.Removed>().Count() == 1 &&
        changes.OfType<Change.Reordered>().Count() == 1 &&
        changes.OfType<Change.Modified>().Count() == 3 &&
        changes.All(c => c.Path.LastSegment is not PathSegment.Member { Id: "CacheRevision" }) &&
        changes.Any(c => c.Path.LastSegment is PathSegment.Member { Id: "ManagementId" }) &&
        changes.OfType<Change.Modified>().Any(c => c.Before is InspectionNode.Scalar { Value: 1.23441d } &&
            c.After is InspectionNode.Scalar { Value: 1.23442d });
});
ProjectedComparison? full = null;
ProjectedComparison? changed = null;
Check("projection_reuse", () => {
    full = Solution.Project(comparison!,false);
    changed = Solution.Project(comparison!,true);
    return full.Changes.Count == 6 && changed.Changes.Count == 6 &&
        full.Changes.All(x => comparison!.Changes.Any(c => ReferenceEquals(c,x.Change))) &&
        changed.Changes.All(x => comparison!.Changes.Any(c => ReferenceEquals(c,x.Change)));
});
Check("hidden_change", () => changed!.Changes.Single(x =>
    x.Change.Path.LastSegment is PathSegment.Member { Id: "ManagementId" }).Visibility == ProjectionVisibility.Hidden &&
    full!.After!.Children.All(x => x.Origin.Node.Segment is not PathSegment.Member { Id: "ManagementId" }));
Check("flatten", () => full!.After!.Children.Any(x => Solution.Name(x,context) == "Detector/Wavelength" &&
    x.Origin.Path.Count == 2 && x.Origin.Node is InspectionNode.Scalar { Value: 260d }) &&
    full.After.Children.All(x => x.Origin.Node.Segment is not PathSegment.Member { Id: "Detector" }));
ProjectedNode Peaks() => full!.After!.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Peaks" });
ProjectedNode Area() => Peaks().Children.Single(x => x.Origin.Node.Segment is PathSegment.Key { Value: 1 })
    .Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Area" });
Check("keyed_display", () => Peaks().Children.Select(x => Solution.Key(x,context)).SequenceEqual(new[]{"0","1","2"}) &&
    Peaks().Children.Select(x => x.Origin.Node.Segment is PathSegment.Key { Value: int id } ? id : int.MinValue).SequenceEqual(new[]{2,1,4}) &&
    Peaks().Children.All(x => x.Children.All(c => c.Origin.Node.Segment is not PathSegment.Member { Id: "Id" })));
Check("value_and_collision", () => Solution.Name(Area(),context) == "Area" &&
    Solution.Value(Area(),context) == "1.234 mg/L" &&
    Solution.Collision(Area(),context) &&
    Area().Origin.Node is InspectionNode.Scalar { Value: 1.23442d });
#if !NATIVE_AOT_PROBE
Check("declarative_contract", () =>
    Attribute.IsDefined(typeof(Method),typeof(GenerateInspectionAttribute)) &&
    Attribute.IsDefined(typeof(Method).GetProperty(nameof(Method.CacheRevision))!,typeof(InspectionIgnoreAttribute)) &&
    Attribute.IsDefined(typeof(Method).GetProperty(nameof(Method.ManagementId))!,typeof(ProjectionIgnoreAttribute)) &&
    Attribute.IsDefined(typeof(Method).GetProperty(nameof(Method.Detector))!,typeof(ProjectionFlattenAttribute)) &&
    Attribute.IsDefined(typeof(Method).GetProperty(nameof(Method.Peaks))!,typeof(ProjectionAsListAttribute)) &&
    Attribute.IsDefined(typeof(Peak).GetProperty(nameof(Peak.Id))!,typeof(InspectionKeyAttribute)) &&
    Attribute.IsDefined(typeof(Peak).GetProperty(nameof(Peak.Id))!,typeof(ProjectionIgnoreAttribute)) &&
    (Attribute.IsDefined(typeof(Peak).GetProperty(nameof(Peak.Area))!,typeof(System.ComponentModel.DataAnnotations.DisplayFormatAttribute)) ||
     Attribute.IsDefined(typeof(Peak).GetProperty(nameof(Peak.Area))!,typeof(PresentationFormatterAttribute))));
#endif
Console.WriteLine($"SCORE {passed}/{total}");
return passed == total ? 0 : 1;
