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
bool smoke = args is ["--smoke"];
int warmups = smoke ? 1 : 3, samples = smoke ? 0 : 9;
var references = Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
    .Append(typeof(GenerateFieldCatalogAttribute).Assembly.Location)
    .Order(StringComparer.Ordinal).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
    optimizationLevel: OptimizationLevel.Release, deterministic: true, concurrentBuild: false,
    nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error);

Console.WriteLine($"Runtime {Environment.Version}, Roslyn {typeof(CSharpCompilation).Assembly.GetName().Version}, {RuntimeInformation.ProcessArchitecture}, warmup={warmups}, median n={samples}");
Console.WriteLine("lists cols_excl_key mode generated_utf8_B dll_B public_types public_props delta_types delta_props generator_us generator_B emit_us emit_B");
foreach (var (lists, columns) in new[] { (1, 2), (1, 10), (1, 100), (1, 500), (10, 10) })
{
    string model = Fixture(lists, columns);
    Trial[] trials = [new("Current", []), new("Struct", ["SI_TREE_STRUCT"]), new("Extension", ["SI_TREE_EXTENSION"])];
    for (int i = -warmups; i < samples; i++)
    for (int j = 0; j < trials.Length; j++)
    {
        // Each mode goes first equally often, including during warmup.
        var trial = trials[(i + warmups + j) % trials.Length];
        var parse = new CSharpParseOptions(LanguageVersion.CSharp14, preprocessorSymbols: trial.Symbols);
        var tree = CSharpSyntaxTree.ParseText(model, parse, "Model.cs", Encoding.UTF8);
        var input = CSharpCompilation.Create("Fixture", [tree], references, options);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new InspectionGenerator().AsSourceGenerator()], parseOptions: parse);

        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
        var elapsed = Stopwatch.GetElapsedTime(start);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        if (i >= 0) trial.Generator.Add(new(elapsed.TotalMicroseconds, allocated));
        if (diagnostics.Any(d => d.Severity >= DiagnosticSeverity.Warning))
            throw new InvalidOperationException(string.Join("\n", diagnostics));

        bytes = GC.GetAllocatedBytesForCurrentThread();
        start = Stopwatch.GetTimestamp();
        var image = Emit(output);
        elapsed = Stopwatch.GetElapsedTime(start);
        allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        if (i >= 0) trial.Emit.Add(new(elapsed.TotalMicroseconds, allocated));

        var generated = driver.GetRunResult().Results.SelectMany(r => r.GeneratedSources)
            .OrderBy(s => s.HintName, StringComparer.Ordinal)
            .Select(s => (s.HintName, s.SourceText.ToString())).ToArray();
        trial.Expected ??= generated;
        trial.Dll ??= image;
        if (!trial.Expected.SequenceEqual(generated) || !trial.Dll.SequenceEqual(image))
            throw new InvalidOperationException($"Non-deterministic output for {lists}x{columns} {trial.Mode}");
        if (i == -1)
        {
            trial.Surface = Surface(image);
            // Compile the exact call against the emitted assembly. Keep it out of all size and time totals.
            var expression = trial.Mode == "Current"
                ? "Model.Fields.Peaks.Area.Select(Model.Fields.Peaks.ByKey(1))"
                : "Model.Fields.Peaks.ByKey(1).Area";
            var consumer = CSharpSyntaxTree.ParseText(
                $"using StructuralInspection; static class Consumer {{ public static FieldSelection Pick() => {expression}; }}",
                parse, "Consumer.cs", Encoding.UTF8);
            Emit(CSharpCompilation.Create("Consumer", [consumer],
                references.Append(MetadataReference.CreateFromImage(image)), options));
        }
    }

    if (smoke)
    {
        Console.WriteLine($"PASS {lists}x{columns} Current Struct Extension");
        continue;
    }
    var baseline = trials[0].Surface;
    foreach (var trial in trials)
    {
        var size = trial.Expected!.Sum(s => Encoding.UTF8.GetByteCount(s.Text));
        var (types, properties) = trial.Surface;
        Console.WriteLine($"{lists} {columns} {trial.Mode} {size} {trial.Dll!.Length} {types} {properties} "
            + $"{types - baseline.Types} {properties - baseline.Properties} {Median(trial.Generator)} {Median(trial.Emit)}");
    }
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

static string Median(List<Cost> values) =>
    $"{values.OrderBy(v => v.Us).ElementAt(values.Count / 2).Us:F2} {values.OrderBy(v => v.Bytes).ElementAt(values.Count / 2).Bytes}";

readonly record struct Cost(double Us, long Bytes);

sealed class Trial(string mode, string[] symbols)
{
    public string Mode { get; } = mode;
    public string[] Symbols { get; } = symbols;
    public List<Cost> Generator { get; } = [];
    public List<Cost> Emit { get; } = [];
    public (string Name, string Text)[]? Expected { get; set; }
    public byte[]? Dll { get; set; }
    public (int Types, int Properties) Surface { get; set; }
}
