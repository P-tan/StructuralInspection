using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using StructuralInspection;

string special = " x\r\ny\r\n\t | <tag>& [test] *! ~ ` \\ 😃 記号 \u0085 ";
var left = new Sheet([new(1, special), new(2, null), new(3, ""), new(4, "same")]);
var right = new Sheet([new(3, special), new(1, null), new(5, ""), new(4, "same")]);
var single = right.Inspect().Project()!;
var comparison = left.CompareStructure(right).Project(changesOnly: false);
RenderLayout[] layouts = [new RenderLayout.Flat(), new RenderLayout.Flat { UseFullPath = false },
    new RenderLayout.Tree(), new RenderLayout.Grouped(), new RenderLayout.Grouped { Depth = 2 }];
SubtreeExpansion[] expansions = [new SubtreeExpansion.Expanded(), new SubtreeExpansion.Collapsed(),
    new SubtreeExpansion.DepthLimited(1)];
foreach (var culture in new[] { "en-US", "ja-JP", "fr-FR" })
foreach (var layout in layouts)
foreach (var expansion in expansions)
foreach (var order in Enum.GetValues<ComparisonRowOrder>())
foreach (var inline in new[] { true, false })
{
    var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo(culture));
    var config = new RenderConfiguration
    {
        Layout = layout, ChangedSubtrees = expansion, RowOrder = order,
        ValueLayout = inline ? new ComparisonValueLayout.Inline() : new ComparisonValueLayout.SideBySide(),
        PathFormat = _ => new() { SegmentPrefix = "[", SegmentSuffix = "]", Separator = " | " }
    };
    Check(single.RenderMarkdown(context, config), w => single.WriteMarkdown(w, context, config));
    Check(single.RenderHtml(context, config), w => single.WriteHtml(w, context, config));
    Check(comparison.RenderMarkdown(context, config), w => comparison.WriteMarkdown(w, context, config));
    Check(comparison.RenderHtml(context, config), w => comparison.WriteHtml(w, context, config));
}

static void Check(string expected, Action<TextWriter> render)
{
    using var writer = new ExternalWriter { NewLine = "\n" };
    render(writer);
    if (writer.ToString() != expected) throw new InvalidOperationException("External output mismatch");
    Console.WriteLine(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(expected))));
}

[GenerateInspection]
public sealed partial record Sheet(IReadOnlyList<Item> Items);
public sealed record Item([property: InspectionKey] int Id, string? Label);
sealed class ExternalWriter : StringWriter;
