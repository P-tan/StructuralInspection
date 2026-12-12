using System.Globalization;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("report")]
public sealed partial record ParityRun([property: FieldId("Rows")] IReadOnlyList<ParityRow>? Rows);
public sealed record ParityRow([property: InspectionKey] int Id, [property: FieldId("Area")] int? Area);

public sealed class FieldSelectionParityTests
{
    // Two unique keys, both orders, and a nullable scalar with two distinct present values.
    private static IEnumerable<ParityRun> Inputs()
    {
        yield return new(Rows: null);
        yield return new([]);
        int?[] values = [null, 0, 1];
        foreach (int key in new[] { 1, 2 })
        foreach (int? first in values)
        {
            yield return new([new(key, first)]);
            foreach (int? second in values)
                yield return new([new(key, first), new(3 - key, second)]);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(2)]
    public void Persisted_selection_preserves_tree_changes_and_rendering_across_definition_paths(int? selectedKey)
    {
        var generated = ParityRun.CreateFieldCatalog();
        var id = generated.Id;
        var reflection = ReflectionInspection.CreateFieldCatalog<ParityRun>(id);
        var defined = FieldCatalog<ParityRun>.Define(id, root =>
            root.Repeat(new("Rows"), run => run.Rows, row => row.Id,
                row => row.Field(new("Area"), item => item.Area)));
        var scope = new FieldReference(id, new("Rows"));
        var binding = selectedKey is int key ? ElementSelector.ByKey(scope, key) : ElementSelector.All(scope);
        var saved = generated.Prepare(new FieldSelection(new(id, new("Area")), binding)).Export();
        var reference = generated.Restore(saved);
        var alternatives = new[] { reflection.Restore(saved), defined.Restore(saved) };
        var context = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        var inputs = Inputs().ToArray();
        foreach (var before in inputs)
        {
            var tree = reference.Inspect(before).RenderMarkdown(context);
            foreach (var view in alternatives)
                Assert.Equal(tree, view.Inspect(before).RenderMarkdown(context));

            foreach (var after in inputs)
            {
                var expected = reference.CompareStructure(before, after);
                var events = expected.Changes.Select(c => (c.GetType(), c.Path)).ToArray();
                var markdown = expected.RenderMarkdown(context);
                foreach (var view in alternatives)
                {
                    var actual = view.CompareStructure(before, after);
                    Assert.Equal(events, actual.Changes.Select(c => (c.GetType(), c.Path)));
                    Assert.Equal(markdown, actual.RenderMarkdown(context));
                }
            }
        }
    }
}
