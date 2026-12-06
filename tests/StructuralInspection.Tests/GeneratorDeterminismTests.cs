using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection.Generator;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class GeneratorDeterminismTests
{
    [Fact]
    public void Fresh_generator_runs_emit_identical_compilable_sources()
    {
        const string source = """
            using StructuralInspection;
            using System.Collections.Generic;
            [GenerateInspection]
            public sealed record Snapshot(IReadOnlyList<Peak> Items, double? Threshold);
            public sealed record Peak([property: InspectionKey] int Id, double Area);
            """;
        var parse = new CSharpParseOptions(LanguageVersion.Preview);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(GenerateInspectionAttribute).Assembly.Location)
            .Append(typeof(ValueCollections.ValueStack<int>).Assembly.Location)
            .Distinct().Select(x=>MetadataReference.CreateFromFile(x)).ToArray();
        string[] Compile()
        {
            var compilation=CSharpCompilation.Create("GeneratorContract",
                [CSharpSyntaxTree.ParseText(source,parse)], references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                    generalDiagnosticOption:ReportDiagnostic.Error,
                    nullableContextOptions:NullableContextOptions.Enable));
            GeneratorDriver driver=CSharpGeneratorDriver.Create(
                generators:[new InspectionGenerator().AsSourceGenerator()],parseOptions:parse);
            driver=driver.RunGeneratorsAndUpdateCompilation(compilation,out var output,out var diagnostics);
            Assert.DoesNotContain(diagnostics,d=>d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error);
            Assert.DoesNotContain(output.GetDiagnostics(),d=>d.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error);
            var generated=driver.GetRunResult().Results.SelectMany(r=>r.GeneratedSources)
                .OrderBy(x=>x.HintName,StringComparer.Ordinal)
                .Select(x=>x.HintName+"\n"+x.SourceText.ToString()).ToArray();
            Assert.NotEmpty(generated);
            return generated;
        }
        Assert.Equal(Compile(),Compile());
    }
}
