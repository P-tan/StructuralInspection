using StructuralInspection;

var left = new Model(1, [new(1,1),new(2,2)], new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["AA"] = 2 });
var right = new Model(2, [new(2,3),new(1,1)], new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["aa"] = 3 });
var before = left.Inspect();
var after = right.Inspect();
var changes = left.Diff(right).ToArray();
if (changes.Length != 4 || changes.OfType<Change.Reordered>().Count() != 1 ||
    !changes.SequenceEqual(before.Diff(after)) ||
    !after.TryGetNode(changes[0].Path, out _) ||
    !before.EnumerateScalars().Any())
    throw new InvalidOperationException("Generated, snapshot or traversal contract failed.");
#if !NATIVE_AOT_PROBE
if (before != ReflectionInspection.Inspect(left) || after != ReflectionInspection.Inspect(right) ||
    !changes.SequenceEqual(ReflectionInspection.Diff(left,right)))
    throw new InvalidOperationException("Reflection parity failed.");
#endif
var late = new Probe(2);
var first = new Probe(1).Diff(late);
if (late.Reads() != 0 || !first.Any() || late.Reads() != 1)
    throw new InvalidOperationException("Direct Diff evaluated more than the first changed member.");
Console.WriteLine("Independent v3 consumer passed.");

[GenerateInspection]
public sealed record Model(int Id, IReadOnlyList<Peak> Peaks, IReadOnlyDictionary<string,int> Map);
public sealed record Peak([property:InspectionKey] int Key, int Value);

[GenerateInspection]
public sealed class Probe(int value)
{
    private int reads;
    public int A { get { reads++; return value; } }
    public int Z => throw new InvalidOperationException("Unnecessary getter.");
    public int Reads() => reads;
}
