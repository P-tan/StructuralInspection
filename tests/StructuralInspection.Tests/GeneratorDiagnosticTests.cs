using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using StructuralInspection.Generator;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class GeneratorDiagnosticTests
{
    [Theory]
    [InlineData("[GenerateFieldCatalog(\"id\")] public record Model(int Value);", "partial")]
    [InlineData("[GenerateFieldCatalog(\" \")] public partial record Model(int Value);", "catalog ID")]
    [InlineData("[GenerateFieldCatalog(\"id\")] public partial record Model(int CreateFieldCatalog);", "CreateFieldCatalog")]
    [InlineData("[GenerateFieldCatalog(\"id\")] public partial record Model([property: FieldId(\" \")] int Value);", "FieldId")]
    [InlineData("public class Outer { [GenerateFieldCatalog(\"id\")] public partial record Model(int Value); }", "partial")]
    public void Invalid_catalog_declarations_are_diagnosed(string model, string expected)
    {
        var diagnostic = Assert.Single(RunSource("using StructuralInspection; " + model));
        Assert.Equal("SI001", diagnostic.Id);
        Assert.Contains(expected, diagnostic.GetMessage());
    }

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
        return RunSource(source, resources);
    }

    private static Diagnostic[] RunSource(string source, params AdditionalText[] resources)
    {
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

    [Theory]
    [InlineData("SeparatorResourceKey=\"Join\", SeparatorResourceType=typeof(Labels)")]
    [InlineData("ComposeName=true, SeparatorResourceKey=\" \", SeparatorResourceType=typeof(Labels)")]
    [InlineData("ComposeName=true, SeparatorResourceKey=\"Join\"")]
    [InlineData("ComposeName=true, SeparatorResourceType=typeof(Labels)")]
    public void Invalid_flatten_separator_resource_reports_a_diagnostic(string arguments)
    {
        var source = """
            using StructuralInspection;
            public static class Labels {}
            public sealed record Inner(int Value);
            [GenerateInspection] public sealed record Sample([property:ProjectionFlatten(ATTRIBUTES)] Inner Item);
            """.Replace("ATTRIBUTES", arguments, StringComparison.Ordinal);
        var diagnostics=RunSource(source);
        Assert.Contains(diagnostics,d=>d.Id=="SI002"&&d.Severity==DiagnosticSeverity.Error);
        Assert.DoesNotContain(diagnostics,d=>d.Id=="CS8785");
    }

    private sealed class Resource(string path, string xml) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(xml);
    }

    private static Resource Neutral() => new("Labels.resx", "<root><data name='Good'><value>Neutral</value></data></root>");
    private static Resource Japanese() => new("Labels.ja.resx", "<root><data name='Good'><value>Japanese</value></data></root>");

    private static string Message(string id, Diagnostic[] diagnostics)
        => Assert.Single(diagnostics,d=>d.Id==id).GetMessage(System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Missing_resource_message_identifies_fully_qualified_type_key_and_configuration()
    {
        const string source = """
            using StructuralInspection;
            [assembly: PresentationResource(typeof(Example.Resources.Labels))]
            namespace Example.Resources { public static class Labels {} }
            namespace Example.Models { [GenerateInspection] public sealed record Peak(double Area); }
            """;
        var message=Message("SI002",RunSource(source));
        Assert.Contains("global::Example.Models.Peak.Area",message);
        Assert.Contains("global::Example.Resources.Labels",message);
        Assert.Contains("DiagnosticCase",message);
        Assert.Contains("Peak_Area",message);
        Assert.Contains("PresentationResource on assembly",message);
        Assert.Contains("{Type}_{Member}",message);
        Assert.Contains("property is missing",message);
        Assert.Contains("public static string",message);
        Assert.Contains("regenerate",message);
        Assert.DoesNotContain("\n",message);
    }

    [Fact]
    public void Invalid_accessor_message_identifies_actual_and_expected_types()
    {
        var message=Message("SI002",Run("Number"));
        Assert.Contains("global::Labels",message);
        Assert.Contains("global::Sample.Value",message);
        Assert.Contains("property is invalid",message);
        Assert.Contains("static int Number",message);
        Assert.Contains("public static string",message);
        Assert.Contains("Fix:",message);
    }

    [Fact]
    public void Missing_neutral_key_message_identifies_file_type_key_and_member()
    {
        var message=Message("SI003",Run("Good",new Resource("Resources/Labels.resx","<root/>")));
        Assert.Contains("Neutral .resx key is missing",message);
        Assert.Contains("global::Labels",message);
        Assert.Contains("global::Sample.Value",message);
        Assert.Contains("Good",message);
        Assert.Contains("Resources/Labels.resx",message);
        Assert.Contains("<data",message);
        Assert.Contains("Fix:",message);
    }

    [Fact]
    public void Ambiguous_neutral_resource_message_lists_all_candidate_paths()
    {
        var message=Message("SI003",Run("Good",new Resource("first/Labels.resx","<root/>"),new Resource("second/Labels.resx","<root/>")));
        Assert.Contains("first/Labels.resx",message);
        Assert.Contains("second/Labels.resx",message);
        Assert.Contains("global::Labels",message);
        Assert.Contains("AdditionalFiles",message);
    }

    [Fact]
    public void Key_collision_message_identifies_both_members_and_resource_type()
    {
        const string source = """
            using StructuralInspection;
            namespace Example;
            public static class Labels { public static string Value => "Label"; }
            [GenerateInspection, PresentationResource(typeof(Labels), KeyPattern = "{Member}")]
            public sealed record A(int Value);
            [GenerateInspection, PresentationResource(typeof(Labels), KeyPattern = "{Member}")]
            public sealed record B(int Value);
            """;
        var message=Message("SI002",RunSource(source));
        Assert.Contains("global::Example.A.Value",message);
        Assert.Contains("global::Example.B.Value",message);
        Assert.Contains("global::Example.Labels",message);
        Assert.Contains("collision",message);
        Assert.Contains("PresentationResourceKey",message);
    }

    [Fact]
    public void Formatter_message_identifies_member_actual_formatter_and_expected_contract()
    {
        const string source = """
            using StructuralInspection;
            using System.Globalization;
            namespace Example;
            public sealed class IntFormatter : IPresentationFormatter<int>
            {
                public static string Format(int value, CultureInfo culture) => value.ToString(culture);
            }
            [GenerateInspection]
            public sealed record Sample([property: PresentationFormatter(typeof(IntFormatter))] double Value);
            """;
        var message=Message("SI005",RunSource(source));
        Assert.Contains("global::Example.Sample.Value",message);
        Assert.Contains("global::Example.IntFormatter",message);
        Assert.Contains("IPresentationFormatter<double>",message);
        Assert.Contains("Fix:",message);
    }

    [Fact]
    public void Unsupported_root_message_identifies_type_and_fix()
    {
        const string source = """
            using StructuralInspection;
            namespace Example;
            [GenerateInspection] public sealed record Sample<T>(T Value);
            """;
        var message=Message("SI001",RunSource(source));
        Assert.Contains("global::Example.Sample",message);
        Assert.Contains("non-generic",message);
        Assert.Contains("Fix:",message);
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData("Number")]
    public void Invalid_accessor_is_an_error(string key)
        => Assert.Contains(Run(key, Neutral()), d => d.Id == "SI002" && d.Severity == DiagnosticSeverity.Error);

    [Fact]
    public void Missing_translation_uses_fallback()
        => Assert.DoesNotContain(Run("Good", Neutral(), new Resource("Labels.ja.resx", "<root />")),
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
            new Resource("two/Labels.resx","<root><data name='Good'><value>B</value></data></root>"));
        Assert.Contains(diagnostics,d=>d.Id=="SI003"&&d.Severity==DiagnosticSeverity.Error);
    }

    [Fact]
    public void Translation_only_registration_does_not_require_neutral_file()
        => Assert.DoesNotContain(Run("Good", Japanese()), d => d.Id.StartsWith("SI", StringComparison.Ordinal));

    [Fact]
    public void Additional_files_are_optional()
        => Assert.DoesNotContain(Run("Good"), d => d.Id.StartsWith("SI", StringComparison.Ordinal));

    [Fact]
    public void Enum_fields_use_the_same_resource_diagnostics()
    {
        Assert.Contains(RunCase("Missing", true, Neutral()), d => d.Id == "SI002");
        Assert.DoesNotContain(RunCase("Good", true, Neutral(), new Resource("Labels.ja.resx", "<root />")), d => d.Id.StartsWith("SI", StringComparison.Ordinal));
        Assert.DoesNotContain(RunCase("Good", true), d => d.Id.StartsWith("SI", StringComparison.Ordinal));
        Assert.DoesNotContain(RunCase("Good", true, Neutral(), Japanese()), d => d.Id.StartsWith("SI", StringComparison.Ordinal));
    }

    [Fact]
    public void Valid_resources_have_no_inspection_diagnostics()
        => Assert.DoesNotContain(Run("Good", Neutral(), Japanese()), d => d.Id.StartsWith("SI", StringComparison.Ordinal));

    [Theory]
    [InlineData("{Type}_{Member}", "Sample_Value")]
    [InlineData("{Member}", "Value")]
    [InlineData("{Namespace}_{Type}_{Member}", "Example_Sample_Value")]
    public void Default_resource_patterns_are_validated(string pattern,string key)
    {
        var source = $$"""
            using StructuralInspection;
            [assembly: PresentationResource(typeof(Example.Labels), KeyPattern = "{{pattern}}")]
            namespace Example;
            public static class Labels { public static string {{key}} => "Label"; }
            [GenerateInspection] public sealed record Sample(int Value);
            """;
        Assert.DoesNotContain(RunSource(source), x=>x.Id.StartsWith("SI",StringComparison.Ordinal));
        Assert.Contains(RunSource(source,new Resource("Labels.resx","<root/>")),x=>x.Id=="SI003");
        Assert.Contains(RunSource(source.Replace("string "+key,"int "+key).Replace("=> \"Label\"","=> 0")),x=>x.Id=="SI002");
    }

    [Theory]
    [InlineData("{Unknown}")]
    [InlineData("{Type")]
    [InlineData("}")]
    [InlineData("")]
    public void Invalid_patterns_are_errors(string pattern)
    {
        var source = $$"""
            using StructuralInspection;
            [assembly: PresentationResource(typeof(Labels), KeyPattern = "{{pattern}}")]
            public static class Labels { public static string Value => "Label"; }
            [GenerateInspection] public sealed record Sample(int Value);
            """;
        Assert.Contains(RunSource(source),x=>x.Id=="SI002");
    }

    [Fact]
    public void Automatic_key_collision_is_rejected_but_explicit_sharing_is_supported()
    {
        const string source = """
            using StructuralInspection;
            [assembly: PresentationResource(typeof(Labels), KeyPattern = "{Member}")]
            public static class Labels { public static string Value => "Label"; }
            [GenerateInspection] public sealed record A(int Value);
            [GenerateInspection] public sealed record B(int Value);
            """;
        Assert.Contains(RunSource(source),x=>x.Id=="SI002");
        Assert.DoesNotContain(RunSource(source.Replace("B(int Value)", "B([property: PresentationResourceKey(nameof(Labels.Value))] int Value)")),x=>x.Id.StartsWith("SI",StringComparison.Ordinal));
    }

    [Fact]
    public void Explicit_key_requires_type_and_cannot_conflict_with_display_name()
    {
        const string source = """
            using StructuralInspection;
            using System.ComponentModel.DataAnnotations;
            [GenerateInspection] public sealed record Sample([property: PresentationResourceKey("Value")] int Value);
            """;
        Assert.Contains(RunSource(source),x=>x.Id=="SI002");
        Assert.Contains(RunSource(source.Replace("PresentationResourceKey(\"Value\")","PresentationResourceKey(\"Value\"), Display(Name=\"literal\")")),x=>x.Id=="SI002");
    }

    [Theory]
    [InlineData("[property: DisplayFormat(DataFormatString = \"{1:F2}\")] double X")]
    [InlineData("[property: DisplayFormat(DataFormatString = \"{0}\")] IReadOnlyList<double> X")]
    [InlineData("[property: PresentationFormatter(typeof(IntFormatter))] double X")]
    [InlineData("[property: PresentationFormatter(typeof(IntFormatter), Target=PresentationFormatTarget.Key)] int X")]
    [InlineData("[property: DisplayFormat(DataFormatString = \"{0}\")][property: PresentationFormatter(typeof(IntFormatter))] int X")]
    public void Invalid_formatter_configuration_is_a_compile_time_error(string parameter)
    {
        var source = "using StructuralInspection; using System; using System.Globalization; using System.Collections.Generic; using System.ComponentModel.DataAnnotations; " +
            "public sealed class IntFormatter : IPresentationFormatter<int> { public static string Format(int x, CultureInfo c) => x.ToString(c); } " +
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

    [Fact]
    public void Optional_schema_rollback_preserves_compilable_supported_schemas()
    {
        const string source = """
            using StructuralInspection;
            using System.Collections.Generic;
            namespace CoverageCases;
            public sealed record Payload(int Count, IReadOnlyList<int> Values);
            public sealed record UnsupportedPayload(int Count, object Unsupported);
            [GenerateInspection]
            public sealed record Sample(int Id,
                [property: InspectionIgnore] UnsupportedPayload Unsupported,
                [property: InspectionIgnore] Payload Supported);
            """;
        AssertCompiles(source);
    }

    [Fact]
    public void Valid_flags_and_collection_shapes_generate_compilable_schemas()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using StructuralInspection;
            namespace CoverageCases;
            [Flags] public enum Bits8 : sbyte { High = sbyte.MinValue }
            [Flags] public enum Bits16 : short { High = short.MinValue }
            [Flags] public enum Bits32 : int { High = int.MinValue }
            [Flags] public enum Bits64 : long { High = long.MinValue }
            public readonly record struct Payload(int Value);
            [GenerateInspection]
            public sealed record Sample(Bits8 A, Bits16 B, Bits32 C, Bits64 D,
                Bits8? Optional, Payload? Maybe,
                IReadOnlyDictionary<string,Payload> Map, IReadOnlySet<Bits8> Set);
            """;
        AssertCompiles(source);
    }

    private static void AssertCompiles(string source)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(GenerateInspectionAttribute).Assembly.Location).Distinct()
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("GeneratedSchemaCoverage",
            new[] { CSharpSyntaxTree.ParseText(source) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new InspectionGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error || d.Id == "CS8785");
        Assert.NotEmpty(driver.GetRunResult().GeneratedTrees);
        Assert.DoesNotContain(generated.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        using var assembly = new MemoryStream();
        var result = generated.Emit(assembly);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
    }
}
