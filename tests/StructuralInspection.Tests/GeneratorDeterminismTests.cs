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
            var extensions=output.GetTypeByMetadataName("StructuralInspection.GeneratedInspectionExtensions");
            Assert.NotNull(extensions);
            var methods=extensions.GetMembers().OfType<IMethodSymbol>()
                .Where(m=>m.IsExtensionMethod).ToArray();
            Assert.Equal(4,methods.Length);
            Assert.All(methods,m=>Assert.Contains(m.Name,new[]{"Inspect","CompareStructure"}));
            foreach(var method in methods)
            {
                var xml=System.Xml.Linq.XElement.Parse(method.GetDocumentationCommentXml()!);
                Assert.False(string.IsNullOrWhiteSpace(xml.Element("summary")?.Value));
                Assert.False(string.IsNullOrWhiteSpace(xml.Element("returns")?.Value));
                Assert.False(string.IsNullOrWhiteSpace(xml.Element("remarks")?.Value));
                Assert.Equal(method.Parameters.Select(x=>x.Name).OrderBy(x=>x,StringComparer.Ordinal),
                    xml.Elements("param").Select(x=>(string?)x.Attribute("name") ?? "").OrderBy(x=>x,StringComparer.Ordinal));
            }
            var generated=driver.GetRunResult().Results.SelectMany(r=>r.GeneratedSources)
                .OrderBy(x=>x.HintName,StringComparer.Ordinal)
                .Select(x=>x.HintName+"\n"+x.SourceText.ToString()).ToArray();
            Assert.NotEmpty(generated);
            return generated;
        }
        Assert.Equal(Compile(),Compile());
    }
}
