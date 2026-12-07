using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using StructuralInspection.Generator;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class GeneratorDiagnosticTests
{
    private static Diagnostic[] Run(string property, params AdditionalText[] resources)
        => RunCase(property, false, resources);

    private static Diagnostic[] RunCase(string property, bool enumField, params AdditionalText[] resources)
    {
        var source = """
            using StructuralInspection;
            using System.ComponentModel.DataAnnotations;
            public static class Labels { public static string Good => "Name"; public static int Number => 1; }
            [GenerateInspection]
            public sealed record Sample([property: Display(Name = "KEY", ResourceType = typeof(Labels))] int Value);
            """;
        if (enumField)
            source = source.Replace("[GenerateInspection]", "public enum Mode { [Display(Name = \"KEY\", ResourceType = typeof(Labels))] Enabled }\n[GenerateInspection]")
                .Replace("[property: Display(Name = \"KEY\", ResourceType = typeof(Labels))] int Value", "Mode Value");
        source = source.Replace("KEY", property);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(GenerateInspectionAttribute).Assembly.Location)
            .Append(typeof(ValueCollections.ValueStack<int>).Assembly.Location).Distinct()
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("DiagnosticCase",
            new[] { CSharpSyntaxTree.ParseText(source) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new InspectionGenerator().AsSourceGenerator() }, resources.ToImmutableArray());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);
        return diagnostics.ToArray();
    }

    private sealed class Resource(string path, string xml) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(xml);
    }

    private static Resource Neutral() => new("Labels.resx", "<root><data name='Good'><value>Neutral</value></data></root>");
    private static Resource Japanese() => new("Labels.ja.resx", "<root><data name='Good'><value>Japanese</value></data></root>");

    [Theory]
    [InlineData("Missing")]
    [InlineData("Number")]
    public void Invalid_accessor_is_an_error(string key)
        => Assert.Contains(Run(key, Neutral()), d => d.Id == "SI002" && d.Severity == DiagnosticSeverity.Error);

    [Fact]
    public void Missing_translation_is_an_error()
        => Assert.Contains(Run("Good", Neutral(), new Resource("Labels.ja.resx", "<root />")),
            d => d.Id == "SI003" && d.Severity == DiagnosticSeverity.Error);

    [Theory]
    [InlineData("<not-root />")]
    [InlineData("<root><data name='Good'>")]
    [InlineData("<root><data name='Good'/></root>")]
    [InlineData("<!DOCTYPE root [<!ENTITY x 'test'>]><root><data name='Good'><value>&x;</value></data></root>")]
    public void Malformed_or_unsafe_resources_report_diagnostics_without_generator_failure(string xml)
    {
        var diagnostics=Run("Good",new Resource("Labels.resx",xml));
        Assert.Contains(diagnostics,d=>d.Id=="SI003"&&d.Severity==DiagnosticSeverity.Error);
        Assert.DoesNotContain(diagnostics,d=>d.Id=="CS8785");
    }

    [Fact]
    public void Ambiguous_resource_families_are_rejected()
    {
        var diagnostics=Run("Good",
            new Resource("one/Labels.resx","<root><data name='Good'><value>A</value></data></root>"),
            new Resource("two/Labels.ja.resx","<root><data name='Good'><value>B</value></data></root>"));
        Assert.Contains(diagnostics,d=>d.Id=="SI003"&&d.Severity==DiagnosticSeverity.Error);
    }

    [Fact]
    public void Missing_neutral_file_is_an_error()
        => Assert.Contains(Run("Good", Japanese()), d => d.Id == "SI003");

    [Fact]
    public void Missing_additional_files_is_a_warning()
        => Assert.Contains(Run("Good"), d => d.Id == "SI004" && d.Severity == DiagnosticSeverity.Warning);

    [Fact]
    public void Enum_fields_use_the_same_resource_diagnostics()
    {
        Assert.Contains(RunCase("Missing", true, Neutral()), d => d.Id == "SI002");
        Assert.Contains(RunCase("Good", true, Neutral(), new Resource("Labels.ja.resx", "<root />")), d => d.Id == "SI003");
        Assert.Contains(RunCase("Good", true), d => d.Id == "SI004");
        Assert.DoesNotContain(RunCase("Good", true, Neutral(), Japanese()), d => d.Id.StartsWith("SI", StringComparison.Ordinal));
    }

    [Fact]
    public void Valid_resources_have_no_inspection_diagnostics()
        => Assert.DoesNotContain(Run("Good", Neutral(), Japanese()), d => d.Id.StartsWith("SI", StringComparison.Ordinal));

    [Theory]
    [InlineData("[property: DisplayFormat(DataFormatString = \"{1:F2}\")] double X")]
    [InlineData("[property: DisplayFormat(DataFormatString = \"{0}\")] IReadOnlyList<double> X")]
    [InlineData("[property: InspectionFormatter(typeof(IntFormatter))] double X")]
    [InlineData("[property: InspectionFormatter(typeof(IntFormatter), Target=InspectionFormatTarget.Key)] int X")]
    [InlineData("[property: DisplayFormat(DataFormatString = \"{0}\")][property: InspectionFormatter(typeof(IntFormatter))] int X")]
    public void Invalid_formatter_configuration_is_a_compile_time_error(string parameter)
    {
        var source = "using StructuralInspection; using System; using System.Globalization; using System.Collections.Generic; using System.ComponentModel.DataAnnotations; " +
            "public sealed class IntFormatter : IInspectionFormatter<int> { public static string Format(int x, CultureInfo c) => x.ToString(c); } " +
            "[GenerateInspection] public sealed record Formatted(" + parameter + ");";
        var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(GenerateInspectionAttribute).Assembly.Location)
            .Append(typeof(ValueCollections.ValueStack<int>).Assembly.Location).Distinct()
            .Select(p=>MetadataReference.CreateFromFile(p));
        var compilation=CSharpCompilation.Create("FormatDiagnostic",new[]{CSharpSyntaxTree.ParseText(source)},refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver=CSharpGeneratorDriver.Create(new InspectionGenerator().AsSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation,out _,out var diagnostics);
        Assert.Contains(diagnostics,d=>d.Id=="SI005"&&d.Severity==DiagnosticSeverity.Error);
    }
}
