using StructuralInspection;

static void Check(bool condition)
{
    if (!condition) throw new InvalidOperationException("Unexpected result.");
}
static void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T error) { Console.WriteLine($"{typeof(T).Name} {error.Message}"); return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}
static int TypeCount(Type type) => 1 + type.GetNestedTypes().Sum(TypeCount);

var catalog = Pair.CreateFieldCatalog();
var input = new Pair(new("L", [new(1), new(2)]), new("R", [new(3)]));
var left = Paths.Left;
var right = Paths.Right;
Check(left.GetType() == right.GetType() && left.Name.Reference != right.Name.Reference);
Check(left.Name.Reference == Pair.Fields.Left.Name.Reference && right.Name.Reference == Pair.Fields.Right.Name.Reference);
Check(left.Rows.Area.Reference == Pair.Fields.Left.Rows.Area.Reference);
Check(right.Rows.Area.Reference == Pair.Fields.Right.Rows.Area.Reference);
var names = catalog.Prepare(left.Name, right.Name).Read(input).Cast<FieldValue.Present>();
Check(names.Select(x => x.Scalar.Value).SequenceEqual(["L", "R"]));
var areas = catalog.Prepare(left.Rows.Where(left.Rows.Area, x => x > 1).Area, right.Rows.All().Area);
Check(areas.Read(input).Cast<FieldValue.Present>().Select(x => x.Scalar.Value).SequenceEqual([2d, 3d]));
var after = input with { Right = new("R", [new(4)]) };
Check(areas.CompareStructure(input, after).Changes.Single() is Change.Modified
    { Before: InspectionNode.Scalar { Value: 3d }, After: InspectionNode.Scalar { Value: 4d } });
var generated = TypeCount(typeof(Pair.Fields));
var shared = new[] { typeof(Paths), typeof(BranchFields<>), typeof(Rows<>), typeof(RowSelection) };
Check(generated == 7 && shared.Length == 4);
Console.WriteLine($"Generated public types {generated}, shared definitions {shared.Length}");
Console.WriteLine($"{left.Rows.Area.Reference.FieldId.Value} != {right.Rows.Area.Reference.FieldId.Value}");

// 共有だけでは左右の取り違えがコンパイルでき、Prepare が拒否する。
var mixed = left.Rows.Where(right.Rows.Area, x => x > 1).Area;
Reject<ArgumentException>(() => catalog.Prepare(mixed));
var taggedLeft = new BranchFields<LeftEdge<Pair>>("auto:m:Left/");
var taggedRight = new BranchFields<RightEdge<Pair>>("auto:m:Right/");
Check(taggedRight.Rows.Area.Reference == right.Rows.Area.Reference);
Check(catalog.Prepare(taggedLeft.Rows.Where(taggedLeft.Rows.Area, x => x > 1).Area)
    .Read(input).Single() is FieldValue.Present { Scalar.Value: 2d });

#if NEGATIVE
_ = Pair.Fields.Left.Rows.Where(Pair.Fields.Right.Rows.Area, x => x > 1);
_ = taggedLeft.Rows.Where(taggedRight.Rows.Area, x => x > 1);
_ = Tree.Fields.Children;
#endif

var path = new TreePath("auto:", []);
var child = path.AllChildren();
var grandchild = child.AllChildren();
Check(child.GetType() == grandchild.GetType());
Check(grandchild.Value.ElementSelectors.Select(s => s.Scope).SequenceEqual([path.Children, child.Children]));
var deep = path;
for (int i = 0; i < 16; i++) deep = deep.AllChildren();
Check(deep.Value.ElementSelectors.Count == 16);
Console.WriteLine(grandchild.Value.Reference.FieldId.Value);
Reject<NotSupportedException>(() => Tree.CreateFieldCatalog());
Reject<NotSupportedException>(() => ReflectionInspection.CreateFieldCatalog<Tree>(new("tree")));

// 同じ FieldSelection を、孫までに限定した明示定義に渡す。
var limited = FieldCatalog<Tree>.Define(new("tree"), root =>
    root.Repeat(path.Children.FieldId, x => x.Children, row =>
        row.Repeat(child.Children.FieldId, x => x.Children, nested =>
            nested.Field(grandchild.Value.Reference.FieldId, x => x.Value))));
var selected = limited.Prepare(grandchild.Value);
var tree = new Tree(1, [new(2, [new(42, [])])]);
Check(selected.Read(tree).Single() is FieldValue.Present { Scalar.Value: 42 });
Reject<ArgumentException>(() => limited.Prepare(grandchild.AllChildren().Value));
Console.WriteLine("OK");

[GenerateFieldCatalog("pair", TypedFields = true)]
public sealed partial record Pair(Branch Left, Branch Right);
public sealed record Branch(string Name, IReadOnlyList<Row> Rows);
public sealed record Row(double Area);

[GenerateFieldCatalog("tree", TypedFields = true)]
public sealed partial record Tree(int Value, IReadOnlyList<Tree> Children);
