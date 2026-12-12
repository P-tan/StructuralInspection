using StructuralInspection;
using System.Runtime.CompilerServices;

static long Cost(Func<object> read)
{
    long start = GC.GetAllocatedBytesForCurrentThread();
    GC.KeepAlive(read());
    return GC.GetAllocatedBytesForCurrentThread() - start;
}

Console.WriteLine("root one_path sibling repeat");
Console.WriteLine($"{Cost(Root)} {Cost(One)} {Cost(Other)} {Cost(One)}");
if (!ReferenceEquals(Root(), Root()) || !ReferenceEquals(One(), One()) || ReferenceEquals(One(), Other()))
    throw new Exception();
Console.WriteLine("first_catalog another_catalog held_catalog");
var first = Cost(() => Model.CreateFieldCatalog());
var catalog = Model.CreateFieldCatalog();
Console.WriteLine($"{first} {Cost(() => Model.CreateFieldCatalog())} {Cost(() => catalog)}");
if (ReferenceEquals(catalog, Model.CreateFieldCatalog())) throw new Exception("shared owner");

if (catalog.Fields.Count != 767) throw new Exception();
var a = (ScalarField<int>)One();
if (a.Reference.FieldId.Value != "auto:m:Node/" + string.Concat(Enumerable.Repeat("m:Left/", 8)) + "m:Value")
    throw new Exception();

[MethodImpl(MethodImplOptions.NoInlining)]
static object Root() => Model.Fields.Node;
[MethodImpl(MethodImplOptions.NoInlining)]
static object One() => Model.Fields.Node.Left.Left.Left.Left.Left.Left.Left.Left.Value;
[MethodImpl(MethodImplOptions.NoInlining)]
static object Other() => Model.Fields.Node.Right.Right.Right.Right.Right.Right.Right.Right.Value;

public sealed record Branch<T>(T Left, T Right);
public sealed record Leaf(int Value);
[GenerateFieldCatalog("test", TypedFields = true)]
public sealed partial record Model(Branch<Branch<Branch<Branch<Branch<Branch<Branch<Branch<Leaf>>>>>>>> Node);
