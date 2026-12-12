using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection.Generator;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class GuideCompilationTests
{
    [Fact]
    public void Standalone_guide_programs_compile_with_the_generator_and_warnings_as_errors()
    {
        // Exclude test-only dependencies from the console application's references.
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Where(path => Path.GetDirectoryName(path) == runtime)
            .Append(typeof(GenerateInspectionAttribute).Assembly.Location)
            .Distinct().Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        var imports = CSharpSyntaxTree.ParseText("""
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Net.Http;
            global using System.Threading;
            global using System.Threading.Tasks;
            """);
        var options = new CSharpCompilationOptions(OutputKind.ConsoleApplication,
            nullableContextOptions: NullableContextOptions.Enable, generalDiagnosticOption: ReportDiagnostic.Error);

        foreach (var file in new[] { "README.md", "docs/usage.md" })
        {
            var programs = Programs(file).ToArray();
            Assert.NotEmpty(programs);
            foreach (var program in programs)
            {
                var compilation = CSharpCompilation.Create("Guide", [imports, program], references, options);
                GeneratorDriver driver = CSharpGeneratorDriver.Create(new InspectionGenerator().AsSourceGenerator());
                driver.RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics);
                var result = generated.Emit(Stream.Null);
                var errors = diagnostics.Concat(result.Diagnostics).Where(d => d.Severity >= DiagnosticSeverity.Warning);
                Assert.True(result.Success && !errors.Any(), string.Join(Environment.NewLine, errors));
            }
        }
    }

    // The README has a complete quickstart. In the guide, mark standalone
    // programs so accidentally deleting their using directive cannot skip a test.
    private static IEnumerable<SyntaxTree> Programs(string file)
    {
        using var stream = typeof(GuideCompilationTests).Assembly.GetManifestResourceStream(file);
        using var reader = new StreamReader(stream!);
        var lines = reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            bool marked = lines[i].Trim() == "<!-- Program.cs -->";
            if (marked)
            {
                i++;
                Assert.True(i < lines.Length && lines[i].Trim() == "```csharp", $"{file}:{i}: expected C# block.");
            }
            if (lines[i].Trim() != "```csharp") continue;

            int start = i + 1;
            while (++i < lines.Length && lines[i].Trim() != "```") { }
            Assert.True(i < lines.Length, $"{file}:{start}: unclosed C# block.");
            var source = string.Join('\n', lines[start..i]);
            if (file != "README.md" && !marked)
            {
                Assert.False(source.Contains("using StructuralInspection;", StringComparison.Ordinal),
                    $"{file}:{start}: add <!-- Program.cs --> before the standalone example.");
                continue;
            }
            // Preserve Markdown line numbers in compiler diagnostics.
            yield return CSharpSyntaxTree.ParseText(new string('\n', start) + source, path: file);
        }
    }
}
