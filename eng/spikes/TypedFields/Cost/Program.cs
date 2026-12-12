using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection;
using StructuralInspection.Generator;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int warmups = 3, samples = 15;
var references = Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
    .Append(typeof(GenerateFieldCatalogAttribute).Assembly.Location)
    .Order(StringComparer.Ordinal).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
using var helper = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("TypedField.cs")!);
string typedSource = helper.ReadToEnd();
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
    optimizationLevel: OptimizationLevel.Release, deterministic: true, concurrentBuild: false,
    nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error);

Console.WriteLine($"Runtime {Environment.Version}, Roslyn {typeof(CSharpCompilation).Assembly.GetName().Version}, {RuntimeInformation.ProcessArchitecture}, warmup={warmups}, median n={samples}");
Console.WriteLine("fields mode generated_utf8_B dll_B fresh_us fresh_B edit_us edit_B noop_us noop_B emit_us emit_B");
foreach (int n in new[] { 10, 100, 500 })
{
    var model = "using StructuralInspection;\n#if SI_SCOPED_ROWS\n[TypedSpike.GenerateTypedFields]\n#endif\n[GenerateFieldCatalog(\"cost\")] public sealed partial class Model {\n"
        + string.Concat(Enumerable.Range(1, n).Select(i => $"public int P{i:D3} {{ get; init; }}\n")) + "}\n";
    Trial[] trials = [new("None"), new("Original"), new("A"), new("A+")];
    // Rotate the starting mode so process load and warmup do not favor one mode.
    for (int i = -warmups; i < samples; i++)
    for (int j = 0; j < trials.Length; j++)
    {
        var trial = trials[(i + warmups + j) % trials.Length];
        var mode = trial.Mode;
        var parse = new CSharpParseOptions(LanguageVersion.CSharp14, preprocessorSymbols: mode switch
        {
            "A" => ["SI_TYPED_FIELDS"],
            "A+" => ["SI_TYPED_FIELDS", "SI_SCOPED_ROWS"],
            _ => []
        });
        SyntaxTree Tree(string text, string path) => CSharpSyntaxTree.ParseText(text, parse, path, Encoding.UTF8);
        var unrelated = Tree("internal class Other { public int X => 1; }", "Other.cs");
        var changed = Tree("internal class Other { public int X => 2; }", "Other.cs");
        var inputs = new List<SyntaxTree> { Tree(model, "Model.cs"), unrelated };
        if (mode is "A" or "A+") inputs.Add(Tree(typedSource, "TypedField.cs"));
        var initial = CSharpCompilation.Create("Fixture", inputs, references, options);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            mode == "None" ? [] : new[] { new InspectionGenerator().AsSourceGenerator() }, parseOptions: parse);

        Compilation Run(Compilation input, List<Cost> results)
        {
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
            var elapsed = Stopwatch.GetElapsedTime(start);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            if (i >= 0) results.Add(new(elapsed.TotalMicroseconds, allocated));
            if (diagnostics.Any(d => d.Severity >= DiagnosticSeverity.Warning))
                throw new InvalidOperationException(string.Join("\n", diagnostics));
            var actual = driver.GetRunResult().Results.SelectMany(r => r.GeneratedSources)
                .OrderBy(s => s.HintName, StringComparer.Ordinal)
                .Select(s => (s.HintName, s.SourceText.ToString())).ToArray();
            trial.Expected ??= actual;
            if (!trial.Expected.SequenceEqual(actual))
                throw new InvalidOperationException($"Generated source changed for {n} {mode}");
            return output;
        }

        var original = Run(initial, trial.Fresh);
        Run(initial, trial.Noop);
        var updated = Run(initial.ReplaceSyntaxTree(unrelated, changed), trial.Edit);
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        var image = Emit(original);
        var elapsed = Stopwatch.GetElapsedTime(start);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        if (i >= 0) trial.Emit.Add(new(elapsed.TotalMicroseconds, allocated));
        trial.Dll ??= image;
        if (!trial.Dll.SequenceEqual(image)) throw new InvalidOperationException("Non-deterministic DLL");
        if (i == -1)
        {
            var root = original.GetTypeByMetadataName("Model")!;
            var fields = root.GetTypeMembers("Fields").SingleOrDefault();
            if (root.GetMembers("CreateFieldCatalog").Length != (mode == "None" ? 0 : 1)
                || (fields?.GetMembers().OfType<IPropertySymbol>().Count(p => p.IsStatic &&
                        p.Type.ToDisplayString() == "TypedSpike.TypedField<int>") ?? 0) != (mode is "A" or "A+" ? n : 0))
                throw new InvalidOperationException($"Unexpected generated API for {n} {mode}");
            Emit(updated);
        }
    }
    foreach (var trial in trials)
    {
        var size = trial.Expected!.Sum(s => Encoding.UTF8.GetByteCount(s.Text));
        Console.WriteLine($"{n} {trial.Mode} {size} {trial.Dll!.Length} {Median(trial.Fresh)} {Median(trial.Edit)} {Median(trial.Noop)} {Median(trial.Emit)}");
    }
}

static string Median(List<Cost> values) =>
    $"{values.OrderBy(v => v.Us).ElementAt(values.Count / 2).Us:F2} {values.OrderBy(v => v.Bytes).ElementAt(values.Count / 2).Bytes}";

static byte[] Emit(Compilation output)
{
    using var dll = new MemoryStream();
    var result = output.Emit(dll);
    if (!result.Success) throw new InvalidOperationException(string.Join("\n", result.Diagnostics));
    return dll.ToArray();
}

readonly record struct Cost(double Us, long Bytes);

sealed class Trial(string mode)
{
    public string Mode { get; } = mode;
    public List<Cost> Fresh { get; } = [];
    public List<Cost> Edit { get; } = [];
    public List<Cost> Emit { get; } = [];
    public List<Cost> Noop { get; } = [];
    public (string Name, string Text)[]? Expected { get; set; }
    public byte[]? Dll { get; set; }
}
