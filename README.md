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

## Localization (v0.2)

Use the standard `DisplayAttribute` with a literal name or a strongly typed public static string resource accessor. `Member.GetDisplayName()` resolves at presentation time; `Member.Id` and equality do not change with culture. Both Inspect and Diff carry the same metadata.

```csharp
[property: Display(Name = nameof(Resources.Threshold), ResourceType = typeof(Resources))]
double Threshold
```

For compile-time validation of resource definitions, add the neutral and localized files to your consumer project:

```xml
<ItemGroup>
  <AdditionalFiles Include="Resources/Resources*.resx" />
</ItemGroup>
```

SI002 = invalid accessor (error); SI003 = missing/invalid/ambiguous resource definition (error); SI004 = no matching resource files supplied (warning). All supplied culture variants must define the key. Resource families match the resource class simple name and must be in one directory; nonstandard naming/custom providers can use SI004 suppression. Missing entire language files cannot be detected without an explicit list of required cultures. See design for constraints.
