using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection;
using StructuralInspection.Generator;

var references = Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
    .Append(typeof(GenerateFieldCatalogAttribute).Assembly.Location)
    .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
    nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error);
const string model = """
    using System.Collections.Generic;
    using StructuralInspection;
    namespace Lab;
    [GenerateFieldCatalog("doc", TypedFields = true)]
    public sealed partial record Doc(IReadOnlyList<Peak> Peaks, IReadOnlyList<Peak> Others);
    public sealed record Peak([property: InspectionKey] int Id, double Area, int Selection, IReadOnlyList<Point> Points);
    public sealed record Point(int X);
    """;

foreach (var mode in new[] { "Current", "SI_TREE_STRUCT", "SI_TREE_EXTENSION" })
{
    bool current = mode == "Current", extension = mode == "SI_TREE_EXTENSION";
    const string tree = "p.ByKey(1).Area", original = "p.Area.Select(p.ByKey(1))";
    var target = current ? original : tree;
    var library = CompileModel(model);
    Check("original", original, current || extension);
    Check("tree", tree, !current);
    Check("name Selection", "p.All().Selection", !current);
    Check("binding", "p.ByKey(1).Binding", true, "RepeatBinding");
    Check("format", "p.Area.Format((n, c) => n.ToString())", true, "FieldFormat");
    Check("key type", "p.ByKey(\"1\").Binding", false, "RepeatBinding");
    Check("wrong column", "p.ByKey(1).Missing", false);
    Check("wrong scope", "p.Where(Doc.Fields.Others.Area, x => x > 0).Binding", false, "RepeatBinding");
    Check("selection is not a value", target, false, "double");
    Check("nested", "p.ByKey(1).Points.ByIndex(0).X", false);
    Check("alias only", target, !extension, alias: true);
    Check("13 consumer", target, !extension, version: LanguageVersion.CSharp13);
    CompileModel(model, LanguageVersion.CSharp13, !extension);
    CompileModel(model.Replace("int Selection", "int Binding"), success: current, expected: "SI001");
    CompileModel(model + "\npublic static class Doc_FieldSelections {}", success: !extension, expected: "CS0101");

    MetadataReference? CompileModel(string text, LanguageVersion language = LanguageVersion.CSharp14,
        bool success = true, string? expected = null)
    {
        var parse = new CSharpParseOptions(language, preprocessorSymbols: [mode]);
        var input = CSharpCompilation.Create("Model", [CSharpSyntaxTree.ParseText(text, parse)], references, options);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new InspectionGenerator().AsSourceGenerator()], parseOptions: parse);
        driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
        using var bytes = new MemoryStream();
        var result = output.Emit(bytes);
        Verify($"model {language} {expected}", diagnostics.Concat(result.Diagnostics), success, expected);
        return success ? MetadataReference.CreateFromImage(bytes.ToArray()) : null;
    }

    void Check(string label, string expression, bool success, string type = "FieldSelection",
        bool alias = false, LanguageVersion version = LanguageVersion.CSharp14)
    {
        var import = alias ? "using Doc = Lab.Doc;" : "using Lab;";
        var code = $$"""
            using StructuralInspection;
            {{import}}
            public static class Use {
                public static {{type}} Pick() { var p = Doc.Fields.Peaks; return {{expression}}; }
            }
            """;
        var usage = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(version));
        var consumer = CSharpCompilation.Create("Use", [usage], references.Append(library!), options);
        Verify(label, consumer.Emit(Stream.Null).Diagnostics, success);
    }

    void Verify(string label, IEnumerable<Diagnostic> diagnostics, bool success, string? expected = null)
    {
        var errors = diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).ToArray();
        var codes = errors.Select(d => d.Id).Distinct().ToArray();
        Console.WriteLine($"{mode} {label} => {(errors.Length == 0 ? "OK" : string.Join(",", codes))}");
        if ((errors.Length == 0) != success || !success && expected != null && !codes.Contains(expected))
            throw new InvalidOperationException($"{mode} {label}: {string.Join("\n", errors.AsEnumerable())}");
    }
}
