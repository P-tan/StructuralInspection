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

var children = new ResultArray<InspectionNode>(before.Children);
var copy = new ResultArray<InspectionNode>([Item("A", 1), Item("B", 2)]);
if (children != copy || children.GetHashCode() != copy.GetHashCode() ||
    children == new ResultArray<InspectionNode>(equivalent.Children) ||
    !ReferenceEquals(children[0], before.Children[0]) ||
    default(ResultArray<string?>) != new ResultArray<string?>([]) ||
    new ResultArray<string?>([null, ""]).Equals(new ResultArray<string?>(["", null])))
    throw new InvalidOperationException("Result array value, order, default or storage contract mismatch.");
