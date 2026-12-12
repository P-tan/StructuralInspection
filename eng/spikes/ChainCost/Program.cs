using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection;
using StructuralInspection.Generator;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var references = Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
    .Append(typeof(GenerateFieldCatalogAttribute).Assembly.Location)
    .Order(StringComparer.Ordinal).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
    optimizationLevel: OptimizationLevel.Release, deterministic: true, concurrentBuild: false,
    nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error);

Console.WriteLine($"Runtime {Environment.Version}, Roslyn {typeof(CSharpCompilation).Assembly.GetName().Version}");
Console.WriteLine("lists nonkey_columns depth generated_utf8_B dll_B public_types public_props");
foreach (var (lists, columns, depth) in new[] { (1, 2, 1), (1, 10, 1), (1, 100, 1), (1, 500, 1), (10, 10, 1),
    (1, 10, 2), (1, 10, 5), (10, 10, 2) })
{
    string model = Fixture(lists, columns);
    for (int level = 1; level < depth; level++)
    {
        var child = level == 1 ? "Peak" : $"Run{level - 1}";
        model = model.Replace($"IReadOnlyList<{child}>", $"IReadOnlyList<Run{level}>")
            + $"public sealed record Run{level}(int Id, IReadOnlyList<{child}> Peaks);\n";
    }
    var parse = new CSharpParseOptions(LanguageVersion.CSharp14);
    var tree = CSharpSyntaxTree.ParseText(model, parse, "Model.cs", Encoding.UTF8);
    var input = CSharpCompilation.Create("Fixture", [tree], references, options);
    GeneratorDriver driver = CSharpGeneratorDriver.Create(
        [new InspectionGenerator().AsSourceGenerator()], parseOptions: parse);
    driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
    if (diagnostics.Any(d => d.Severity >= DiagnosticSeverity.Warning))
        throw new InvalidOperationException(string.Join("\n", diagnostics));
    var image = Emit(output);
    var generatedBytes = driver.GetRunResult().Results.SelectMany(r => r.GeneratedSources)
        .Sum(s => Encoding.UTF8.GetByteCount(s.SourceText.ToString()));
    var (types, properties) = Surface(image);
    Console.WriteLine($"{lists} {columns} {depth} {generatedBytes} {image.Length} {types} {properties}");
}

static string Fixture(int lists, int columns)
{
    var code = new StringBuilder("using System.Collections.Generic;\nusing StructuralInspection;\n")
        .Append("[GenerateFieldCatalog(\"cost\", TypedFields = true)] public sealed partial class Model {\n");
    for (int i = 0; i < lists; i++)
    {
        string name = i == 0 ? "Peaks" : $"Peaks{i}";
        code.Append($"public IReadOnlyList<Peak> {name} {{ get; init; }} = [];\n");
    }
    code.Append("}\npublic sealed class Peak {\n[InspectionKey] public int Id { get; init; }\n")
        .Append("public int Area { get; init; }\n");
    for (int i = 1; i < columns; i++)
        code.Append($"public int P{i:D3} {{ get; init; }}\n");
    return code.Append("}\n").ToString();
}

static (int Types, int Properties) Surface(byte[] image)
{
    using var pe = new PEReader(new MemoryStream(image));
    var metadata = pe.GetMetadataReader();
    bool Visible(TypeDefinition type) => (type.Attributes & TypeAttributes.VisibilityMask) switch
    {
        TypeAttributes.Public => true,
        TypeAttributes.NestedPublic => Visible(metadata.GetTypeDefinition(type.GetDeclaringType())),
        _ => false
    };
    int types = 0, properties = 0;
    foreach (var handle in metadata.TypeDefinitions)
    {
        var type = metadata.GetTypeDefinition(handle);
        if (!Visible(type)) continue;
        types++;
        foreach (var property in type.GetProperties())
        {
            var getter = metadata.GetPropertyDefinition(property).GetAccessors().Getter;
            if (!getter.IsNil && (metadata.GetMethodDefinition(getter).Attributes & MethodAttributes.MemberAccessMask)
                == MethodAttributes.Public) properties++;
        }
    }
    return (types, properties);
}

static byte[] Emit(Compilation compilation)
{
    using var dll = new MemoryStream();
    var result = compilation.Emit(dll);
    if (!result.Success) throw new InvalidOperationException(string.Join("\n", result.Diagnostics));
    return dll.ToArray();
}
