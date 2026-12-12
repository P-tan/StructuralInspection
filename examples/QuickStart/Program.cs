using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var tree = after.Inspect();
var changes = before.CompareStructure(after).Changes.ToArray();

if (tree is not InspectionNode.Group || changes.Length != 3 ||
    changes.Count(c => c is Change.Modified) != 1 ||
    changes.Count(c => c is Change.Added) != 1 ||
    changes.Count(c => c is Change.Removed) != 1)
    throw new InvalidOperationException("Inspection contract failed.");

foreach (var change in changes)
    Console.WriteLine(change.GetType().Name);

[GenerateInspection]
public sealed record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
