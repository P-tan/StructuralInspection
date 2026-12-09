using StructuralInspection;
using StructuralInspection.V3;

static InspectionNode.Scalar Item(string name, int value) =>
    InspectionNode.Scalar.Create(new PathSegment.Member(name), value);

var before = new InspectionNode.Group(PathSegment.Root.Instance, GroupKind.Object, [Item("A", 1), Item("B", 2)]);
var equivalent = new InspectionNode.Group(PathSegment.Root.Instance, GroupKind.Object, [Item("B", 2), Item("A", 1)]);
var after = new InspectionNode.Group(PathSegment.Root.Instance, GroupKind.Object, [Item("A", 3), Item("B", 2)]);
if (!before.Equals(equivalent) || before.GetHashCode() != equivalent.GetHashCode() || before.Diff(equivalent).Any())
    throw new InvalidOperationException("Unordered structural equality mismatch.");
if (before.Diff(after).Single() is not Change.Modified modified ||
    modified.Path.Count != 1 ||
    !after.TryGetNode(modified.Path, out var changed) ||
    !ReferenceEquals(changed, modified.After))
    throw new InvalidOperationException("Snapshot Diff or traversal mismatch.");
if (typeof(InspectionNode).Assembly.GetReferencedAssemblies().Any(x => x.Name == "ValueCollections"))
    throw new InvalidOperationException("Unexpected ValueCollections assembly reference.");
Console.WriteLine("V3 core model compiled and ran without ValueCollections.");

var children = before.Children;
var copy = new InspectionArray<InspectionNode>([Item("A", 1), Item("B", 2)]);
if (children != copy || children.GetHashCode() != copy.GetHashCode() ||
    children == equivalent.Children ||
    !ReferenceEquals(children[0], before.Children[0]) ||
    default(InspectionArray<string?>) != new InspectionArray<string?>([]) ||
    new InspectionArray<string?>([null, ""]).Equals(new InspectionArray<string?>(["", null])))
    throw new InvalidOperationException("Result array value, order, default or storage contract mismatch.");

var policies = BclCollectionPolicies.Instance;
var keys = StringComparer.OrdinalIgnoreCase;
var left = new Dictionary<string,int>(keys) { ["A"] = 1 };
var right = new Dictionary<string,int>(keys) { ["a"] = 2 };
InspectionNode InspectInt(int v,PathSegment s) => InspectionNode.Scalar.Create(s,v);
IEnumerable<Change> NoFallback(int x,int y,InspectionPath path) =>
    throw new InvalidOperationException("Unexpected structural fallback.");
var mapChange = InspectionRuntime.DiffMapV3(policies,left,right,InspectionPath.Root,
    left.GetType(),InspectInt,InspectInt,NoFallback,true,null,null,null).Single();
if (mapChange is not Change.Modified { Before.Segment: PathSegment.Key { Value: "A" },
    After.Segment: PathSegment.Key { Value: "a" } })
    throw new InvalidOperationException("Direct BCL map comparer or original spelling was lost.");
int read = 0;
InspectionNode Read(int value,PathSegment s)
{
    if (++read > 2) throw new InvalidOperationException("Read beyond first change.");
    return InspectInt(value,s);
}
if (!InspectionRuntime.DiffSequenceV3<int>(policies,new[]{1,2,3},new[]{4,5,6},
    InspectionPath.Root,typeof(int[]),Read,Read,NoFallback,true,null).Any() || read != 2)
    throw new InvalidOperationException("Direct sequence Diff did not short-circuit.");
