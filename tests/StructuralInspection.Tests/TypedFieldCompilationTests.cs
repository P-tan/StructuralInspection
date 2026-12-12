using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using StructuralInspection.Generator;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class TypedFieldCompilationTests
{
    [Fact]
    public void Consumers_of_an_emitted_assembly_must_use_the_declared_value_key_and_row_scope()
    {
        const string models = """
            using System.Collections.Generic;
            using StructuralInspection;
            [GenerateFieldCatalog("model", TypedFields = true)]
            public sealed partial record Model(string Name, Device Pump, Device Detector, IReadOnlyList<Reading> Rows,
                IReadOnlyList<Reading> Previous, IReadOnlyList<Sample> Samples,
                IReadOnlyList<Entry<string>> Required, IReadOnlyList<Entry<string?>> Optional);
            public sealed record Entry<T>(T Value);
            public sealed record Device(string Name);
            public sealed record Reading([property: InspectionKey] int Id, decimal Area, string? Note,
                Device Info, IReadOnlyList<Sample> Parts, IReadOnlyList<Sample> Rows);
            public sealed record Sample(int Count, string Binding);
            [GenerateFieldCatalog("renamed", TypedFields = true)]
            public sealed partial record Renamed([property: FieldId("auto:m:Name")] string NewName);
            [GenerateFieldCatalog("legacy")]
            public sealed partial record Legacy(int Fields);
            [GenerateFieldCatalog("plain")]
            public sealed partial record Plain(string Name);
            """;
        var generated = Generate(models, out var diagnostics);
        Assert.Empty(diagnostics);
        using var assembly = new MemoryStream();
        var result = generated.Emit(assembly);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        const string positive = """
            using System.Collections.Generic;
            using StructuralInspection;
            public static class Consumer
            {
                public static void Use()
                {
                    var catalog = Model.CreateFieldCatalog();
                    var rows = Model.Fields.Rows;
                    var row = rows.ByKey(7);
                    var samples = Model.Fields.Samples;
                    FieldSelection area = row.Area;
                    _ = catalog.Prepare(Model.Fields.Name, area, rows.All().Note, samples.ByIndex(0).Count);
                    _ = catalog.Prepare(Model.Fields.Pump.Name, Model.Fields.Detector.Name, row.Info.Name,
                        row.Parts.ByIndex(0).Count, rows.All().Parts.All().Binding);
                    _ = catalog.Prepare(rows.Where(rows.Info.Name, n => n == "Pump").Parts.All().Count);
                    _ = catalog.Prepare(rows.ByKey(7).Rows.All().Count);
                    var filter = rows.Where(rows.Area, value => value > 0m);
                    var display = catalog.CreatePresentation(
                        rows.Area.Format((value, context) => value.ToString("F2", context.Culture)),
                        rows.Note.Format((text, _) => text?.Trim()));
                    var match = rows.WhereDisplayValue(rows.Area, PresentationContext.Current,
                        text => text.Contains("12"), display);
                    _ = catalog.Prepare(filter.Note, match.Area);
                    _ = rows.Area.WithComparer(catalog, EqualityComparer<decimal>.Default).Prepare(area);
                    _ = catalog.Prepare(new FieldSelection(rows.Area.Reference, ElementSelector.ByKey(rows.Reference, 7)));
                    _ = ElementSelector.All(rows.Reference);
                    _ = Model.Fields.Required.Value.Format((text, _) => text.Trim());
                    _ = Model.Fields.Optional.Value.Format((text, _) => text?.Trim());
                    _ = Renamed.CreateFieldCatalog().Prepare(Renamed.Fields.NewName);
                    _ = new Legacy(7).Fields;
                }
            }
            """;
        var consumer = CSharpCompilation.Create("Consumer", [CSharpSyntaxTree.ParseText(positive)],
            generated.References.Append(MetadataReference.CreateFromImage(assembly.ToArray())), generated.Options);
        var emitted = consumer.Emit(Stream.Null);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));

        // Compile all invalid calls together, checking the diagnostic on each individual line.
        const string negative = """
            using System;
            using StructuralInspection;
            public static class Invalid
            {
                public static void Use()
                {
                    var rows = Model.Fields.Rows;
                    var previous = Model.Fields.Previous;
                    _ = Plain.Fields; // CS0117
                    _ = Renamed.Fields.Name; // CS0117
                    _ = rows.Aera; // CS1061
                    _ = rows.ByKey("7"); // CS1503
                    _ = rows.ByIndex(0); // CS1061
                    _ = Model.Fields.Samples.ByKey(7); // CS1061
                    var catalog = Model.CreateFieldCatalog();
                    _ = catalog.Prepare(rows.Area); // CS1503
                    _ = catalog.Prepare(rows.Info.Name); // CS1503
                    _ = catalog.Prepare(rows.ByKey(7).Parts.Count); // CS1503
                    _ = rows.ByKey(7).Parts.ByKey(0); // CS1061
                    _ = rows.ByKey(7).Binding; // CS1061
                    _ = rows.Area.Select(); // CS1061
                    _ = rows.Area.Select(previous.ByKey(7)); // CS1061
                    _ = rows.Where(previous.Info.Name, n => n == "Pump"); // CS1503
                    _ = rows.Where(previous.Area, value => value > 0m); // CS1503
                    _ = rows.WhereDisplayValue(previous.Area, PresentationContext.Current, text => true); // CS1503
                    _ = rows.Area.Select(rows.All(), rows.All()); // CS1061
                    _ = Model.Fields.Name.Select(rows.All()); // CS1061
                    _ = Model.Fields.Name.Select(); // CS1061
                    _ = rows.Area.Format((value, _) => value.Length.ToString()); // CS1061
                    _ = rows.Area.WithComparer(Model.CreateFieldCatalog(), StringComparer.Ordinal); // CS1503
                    _ = rows.Where(rows.Area, value => value.Length > 0); // CS1061
                    _ = rows.Note.Format((text, _) => text.Trim()); // CS8602
                    _ = Model.Fields.Optional.Value.Format((text, _) => text.Trim()); // CS8602
                }
            }
            """;
        var invalid = CSharpSyntaxTree.ParseText(negative);
        var expected = invalid.GetText().Lines.Where(line => line.ToString().Contains("// CS"))
            .Select(line => (line.LineNumber, line.ToString()[^6..]));
        var actual = consumer.AddSyntaxTrees(invalid).GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => (d.Location.GetLineSpan().StartLinePosition.Line, d.Id))
            .OrderBy(item => item.Line);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("int Fields")]
    [InlineData("IReadOnlyList<Reading> Rows")]
    public void Typed_field_name_collisions_are_generator_errors(string member)
    {
        Generate($$"""
            using System.Collections.Generic;
            using StructuralInspection;
            [GenerateFieldCatalog("model", TypedFields = true)]
            public sealed partial record Model({{member}});
            public sealed record Reading(int Reference);
            """, out var diagnostics);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("SI001", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Theory]
    [InlineData("[InspectionAtomic] public sealed partial record Model(int Value);")]
    [InlineData("public sealed partial class Model : List<int> { }")]
    [InlineData("public partial interface Model : IBase { } public interface IBase { int Fields { get; } }")]
    public void Non_object_or_conflicting_root_does_not_emit_phantom_selectors(string declaration)
    {
        Generate($$"""
            using System.Collections.Generic;
            using StructuralInspection;
            [GenerateFieldCatalog("model", TypedFields = true)]
            {{declaration}}
            """, out var diagnostics);
        var error = Assert.Single(diagnostics);
        Assert.Equal("SI001", error.Id);
        Assert.Contains("Typed fields", error.GetMessage());
    }

    [Fact]
    public void Repeated_groups_emit_one_definition_per_node_and_compile_a_deep_path()
    {
        var source = BinaryTree("int Value");
        string left = "Root.Fields.Node" + string.Concat(Enumerable.Repeat(".Left", 20));
        var output = Generate(source + $"public static class Example {{ public static FieldSelection Read() => {left}.Value; }}",
            out var diagnostics);
        Assert.Empty(diagnostics);
        var tree = Assert.Single(output.SyntaxTrees, t => t.FilePath.Contains("FieldCatalog."));
        var groups = tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>();
        Assert.Equal(20, groups.Count(c => c.Identifier.Text.StartsWith("Shared", StringComparison.Ordinal)));
        var result = output.Emit(Stream.Null);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
    }

    [Fact]
    public void Shared_paths_still_check_depth()
    {
        var source = "using StructuralInspection; [GenerateFieldCatalog(\"tree\", TypedFields = true)] " +
            "public partial record Root(Level0 Node);" + string.Join("\n", Enumerable.Range(0, 127).Select(i =>
                $"public sealed record Level{i}(Level{i + 1} Left, Level{i + 1} Right);")) +
            "public sealed record Level127(int Value);";
        Generate(source, out var diagnostics);
        Assert.Contains("expansion limit", Assert.Single(diagnostics).GetMessage());
    }

    private static string BinaryTree(string leaf)
    {
        var levels = Enumerable.Range(0, 20).Select(i =>
            $"public sealed record Level{i}(Level{i + 1} Left, Level{i + 1} Right);");
        return "using StructuralInspection; [GenerateFieldCatalog(\"tree\", TypedFields = true)] " +
            "public partial record Root(Level0 Node);" + string.Join("\n", levels) + $"public sealed record Level20({leaf});";
    }

    [Fact]
    public void Repeated_list_scopes_are_bounded_even_when_the_number_of_schema_types_is_small()
    {
        var source = BinaryTree("Row[] Rows") + "public sealed record Row(int Value);";
        var output = Generate(source, out var diagnostics);
        Assert.Equal("SI001", Assert.Single(diagnostics).Id);
        Assert.Contains("expansion limit", diagnostics[0].GetMessage());
        Assert.DoesNotContain(output.SyntaxTrees, tree => tree.FilePath.Contains("FieldCatalog."));
    }

    private static CSharpCompilation Generate(string source, out Diagnostic[] diagnostics)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Append(typeof(GenerateFieldCatalogAttribute).Assembly.Location)
            .Distinct().Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Models", [CSharpSyntaxTree.ParseText(source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new InspectionGenerator().AsSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var reported);
        diagnostics = reported.ToArray();
        return (CSharpCompilation)generated;
    }
}
