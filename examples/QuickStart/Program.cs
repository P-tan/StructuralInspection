using StructuralInspection;

var before = new Document([new Peak(1, 120), new Peak(2, 200)]);
var after = new Document([new Peak(1, 135), new Peak(3, 300)]);
var tree = after.Inspect();
var changes = before.Diff(after).ToArray();

if (tree is not Group || changes.Length != 3 ||
    changes.Count(c => c.Kind == ChangeKind.Modified) != 1 ||
    changes.Count(c => c.Kind == ChangeKind.Added) != 1 ||
    changes.Count(c => c.Kind == ChangeKind.Removed) != 1)
    throw new InvalidOperationException("Inspection contract failed.");

foreach (var change in changes)
    Console.WriteLine(change.Kind);

[GenerateInspection]
public sealed record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
