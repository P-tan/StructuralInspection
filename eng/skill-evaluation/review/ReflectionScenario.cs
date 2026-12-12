using System.Globalization;
using StructuralInspection;

// Scenario: an existing external model cannot be annotated or wrapped.
// Only Active uses a composite key; History remains positional.
// Compare Audit but omit it from the view. Ignore volatile Cache entirely.
// Detect display collision, then reformat only one original path.
var before = new Run(10, 100,
    [new(1, 1, "Peak", 1.23441), new(2, 1, "Ref", 2)],
    [new(1, 1, "Stable", 3), new(2, 1, "Stable", 3)]);
var after = new Run(11, 200,
    [new(2, 1, "REF", 2), new(1, 1, "PEAK", 1.23442)],
    [new(2, 1, "Stable", 3), new(1, 1, "Stable", 3)]);

var ib = InspectionConfiguration.CreateBuilder();
ib.For<Run>().Member(x => x.Cache).Ignore();
ib.For<Run>().Member(x => x.Active).Elements<Reading>().KeyBy(x => (x.Channel, x.Number));
ib.For<Reading>().Positional();
ib.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
var inspection = ib.Build();
var comparison = ReflectionInspection.CompareStructure<Run>(before, after, inspection);
var changes = ReflectionInspection.CompareStructure<Run>(before, after, inspection).Changes.ToArray();
if (changes.Length != 5 || !changes.SequenceEqual(comparison.Changes) ||
    changes.OfType<Change.Reordered>().Count() != 1 ||
    changes.OfType<Change.Modified>().Count() != 4 ||
    changes.Any(c => c.Path.LastSegment is PathSegment.Member { Id: "Cache" or "Label" }))
    throw new InvalidOperationException("Scoped comparison contract failed.");

var area = changes.OfType<Change.Modified>().Single(c =>
    c.Path.LastSegment is PathSegment.Member { Id: "Area" });
if (area.Before is not InspectionNode.Scalar { Value: 1.23441d } ||
    area.After is not InspectionNode.Scalar { Value: 1.23442d } ||
    !area.Path.Any(s => s is PathSegment.Key { Value: ValueTuple<int,int> key } && key == (1,1)) ||
    !comparison.After.TryGetNode(area.Path, out var original) ||
    original is not InspectionNode.Scalar { Value: 1.23442d })
    throw new InvalidOperationException("Typed path/value contract failed.");

if (changes.OfType<Change.Modified>().Count(c =>
        c.Path.LastSegment is PathSegment.Member { Id: "Channel" } &&
        c.Path.Any(s => s is PathSegment.Index)) != 2)
    throw new InvalidOperationException("Other collection must remain positional.");

var pb = ProjectionConfiguration.CreateBuilder();
pb.For<Run>().Member(x => x.Audit).Ignore();
pb.For<Run>().Member(x => x.Active).AsList();
var view = comparison.Project(pb.Build(), changesOnly: false);
if (view.Changes.Count != 5 ||
    view.Changes.Single(c => c.Change.Path.LastSegment is PathSegment.Member { Id: "Audit" })
        .Visibility != ProjectionVisibility.Hidden)
    throw new InvalidOperationException("Projection changed comparison semantics.");

var active = view.After!.Children.Single(row =>
    row.Origin.Node.Segment is PathSegment.Member { Id: "Active" });
var peak = active.Children.Single(row =>
    row.Origin.Node.Segment is PathSegment.Key { Value: ValueTuple<int,int> key } && key == (1,1));
var row = peak.Children.Single(row => row.Origin.Path.Equals(area.Path));
var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
var sb = PresentationConfiguration.CreateBuilder();
sb.For<Reading>().Member(x => x.Area).DisplayName("面積");
sb.For<Reading>().Member(x => x.Area).Formatter((value, culture) => value.ToString("F3", culture) + " mg/L");
var presentation = sb.Build();
if (peak.GetDisplayKey(context) != "1" || row.GetDisplayName(context, presentation) != "面積" ||
    row.GetChangeDisplay(context, presentation) is not
        { Before: "1.234 mg/L", After: "1.234 mg/L", HasDisplayCollision: true })
    throw new InvalidOperationException("Presentation contract failed.");
sb.At(area.Path).Formatter<double>((value, culture) => value.ToString("F5", culture));
if (row.GetChangeDisplay(context, sb.Build()) is not
        { Before: "1.23441", After: "1.23442", HasDisplayCollision: false } ||
    row.GetChangeDisplay(context, presentation) is not { HasDisplayCollision: true } ||
    !view.Changes.All(c => comparison.Changes.Any(originalChange => ReferenceEquals(c.Change, originalChange))))
    throw new InvalidOperationException("Path override or reuse failed.");

Console.WriteLine("Reflection scenario PASS");

public sealed record Run(int Audit, int Cache, IReadOnlyList<Reading> Active, IReadOnlyList<Reading> History);
public sealed record Reading(int Channel, int Number, string Label, double Area);
