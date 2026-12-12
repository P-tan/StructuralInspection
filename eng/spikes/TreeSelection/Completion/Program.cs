using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

var directory = Path.GetFullPath(args.Single());
using var workspace = new AdhocWorkspace();
var project = workspace.AddProject("Report", LanguageNames.CSharp)
    .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
    .WithParseOptions(new CSharpParseOptions(LanguageVersion.CSharp14))
    .AddMetadataReferences(Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
        .Concat(new[] { "StructuralInspection.dll", "Model.dll" }.Select(file => Path.Combine(directory, file)))
        .Select(path => MetadataReference.CreateFromFile(path)));
Console.WriteLine($"Roslyn {typeof(CompletionService).Assembly.GetName().Version}");
foreach (var import in new[] { "using Chromatography;", "using Run = Chromatography.Run;" })
foreach (var expr in new[] { "peaks.", "peaks.ByKey(1).", "peaks.All().", "peaks.Area." })
{
    var code = $$"""
        using StructuralInspection;
        {{import}}
        class Example { void Report() { var peaks = Run.Fields.Peaks; var field = {{expr}}$$CURSOR; } }
        """;
    var position = code.IndexOf("$$CURSOR", StringComparison.Ordinal);
    var document = project.AddDocument("Report.cs", SourceText.From(code.Replace("$$CURSOR", "")));
    var service = CompletionService.GetService(document)!;
    var results = await service.GetCompletionsAsync(document, position, CompletionTrigger.CreateInsertionTrigger('.'));
    if (expr == "peaks.ByKey(1).")
    {
        foreach (var item in results.ItemsList.Where(i => i.DisplayText == "Area"))
        {
            var change = await service.GetChangeAsync(document, item);
            var updated = (await document.GetTextAsync()).WithChanges(change.TextChange);
            var compilation = (await document.WithText(updated).Project.GetCompilationAsync())!;
            var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
            Console.WriteLine($"Accept Area => {updated.ToString().ReplaceLineEndings(" ")}");
        }
    }
    var names = results.ItemsList.Select(item => item.DisplayText).Distinct().Order(StringComparer.Ordinal);
    Console.WriteLine($"{import} {expr} => {string.Join(", ", names)}");
}
