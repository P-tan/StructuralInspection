using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection.Generator;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class UnsupportedSchemaTests
{
    [Theory]
    [InlineData("[GenerateInspection] public class Empty { }")]
    [InlineData("[GenerateInspection] public sealed record Root(int[,] X);")]
    [InlineData("[GenerateInspection] public sealed record Root(IAmbiguous X); public interface ILeft { int Value { get; } } public interface IRight { int Value { get; } } public interface IAmbiguous : ILeft, IRight { }")]
    [InlineData("[GenerateInspection] public sealed record Generic<T>(T X);")]
    [InlineData("[GenerateInspection] file sealed record FileLocal(int X);")]
    [InlineData("[GenerateInspection] public ref struct RefLike { public int X => 1; }")]
    [InlineData("[GenerateInspection] public sealed record Root(object X);")]
    [InlineData("[GenerateInspection] public sealed record Root(IEnumerable<int> X);")]
    [InlineData("[GenerateInspection] public sealed record Root([property:InspectionAtomic,InspectionStructural] int X);")]
    [InlineData("[GenerateInspection] public sealed record Root([property:InspectionStructural] int X);")]
    [InlineData("[GenerateInspection] public sealed record Root { public Span<int> X => default; }")]
    [InlineData("[GenerateInspection] public sealed record Root([property:InspectionId(\"same\")] int X,[property:InspectionId(\"same\")] int Y);")]
    [InlineData("[GenerateInspection] public sealed record Root([property:InspectionId(null!)] int X);")]
    [InlineData("[GenerateInspection] public sealed record Root(IReadOnlyList<Item> Items); public sealed record Item([property:InspectionKey] int X,[property:InspectionKey] int Y);")]
    [InlineData("[GenerateInspection] public sealed record Root(Expanding<int> Node); public sealed record Expanding<T>(Expanding<List<T>>? Next);")]
    public void Unsupported_models_report_SI001_without_emitting_invalid_source(string model)
    {
        var source="using System; using System.Collections.Generic; using StructuralInspection;\n"+model;
        var parse=new CSharpParseOptions(LanguageVersion.Preview);
        var refs=((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(GenerateInspectionAttribute).Assembly.Location)
            .Append(typeof(ValueCollections.ValueStack<int>).Assembly.Location)
            .Distinct().Select(p=>MetadataReference.CreateFromFile(p));
        var compilation=CSharpCompilation.Create("UnsupportedSchema",
            [CSharpSyntaxTree.ParseText(source,parse)],refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,nullableContextOptions:NullableContextOptions.Enable));
        GeneratorDriver driver=CSharpGeneratorDriver.Create(generators:[new InspectionGenerator().AsSourceGenerator()],parseOptions:parse);
        driver=driver.RunGeneratorsAndUpdateCompilation(compilation,out _,out var diagnostics);
        Assert.Contains(diagnostics,d=>d.Id=="SI001"&&d.Severity==DiagnosticSeverity.Error);
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
        Assert.DoesNotContain(diagnostics,d=>d.Id=="CS8785");
    }
}
