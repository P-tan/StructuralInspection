using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class ReportValueCompilationTests
{
    [Fact]
    public void Consumers_can_copy_published_states_but_cannot_add_one_through_the_record_copy_constructor()
    {
        const string source = """
            using StructuralInspection;
            public static class Consumer
            {
                public static ReportValue<int>[] Values() =>
                [
                    new ReportValue<int>.Value(1) with { Data = 2 },
                    new ReportValue<int>.Text("ok"),
                    new ReportValue<int>.Unavailable("ND"),
                    new ReportValue<int>.Error("E")
                ];
            }
            public sealed record Unexpected() : ReportValue<int>(new ReportValue<int>.Value(0));
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Append(typeof(ReportValue<>).Assembly.Location)
            .Distinct().Select(path => MetadataReference.CreateFromFile(path));
        var tree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create("ExternalReportConsumer", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var error = Assert.Single(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("CS0534", error.Id);
        Assert.Equal("Unexpected", tree.GetText().ToString(error.Location.SourceSpan));
    }
}
