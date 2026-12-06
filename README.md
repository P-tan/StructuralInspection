# StructuralInspection

Compile-time inspection and structural diff of immutable snapshots for .NET 10.
No runtime reflection or dependency on Value Collections.

```csharp
using StructuralInspection;
[GenerateInspection]
public sealed record Document(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);

// In a consumer referencing the package:
var tree = before.Inspect();
var changes = before.Diff(after);
```

See [design](docs/design.md). The initial release is private; the NuGet package includes the analyzer.
