using System.Net;

namespace StructuralInspection;

// Headers, state labels, headings and notes are raw text. Row and list cells
// contain only escaped data and markup introduced by this writer.
internal abstract class ReportWriter
{
    internal abstract string Escape(string text);
    internal abstract string State(string label);
    internal abstract void Header(params string[] labels);
    internal abstract void Row(string name, params string[] values);
    internal abstract void ListItem(int depth, string name, string value);
    internal abstract void Heading(string text);
    internal abstract void Note(string text);
    internal abstract void End();
}

internal sealed class MarkdownReportWriter(TextWriter writer) : ReportWriter
{
    private bool separate;

    internal override string Escape(string text) => MarkdownCellEncoding.Escape(text);
    internal override string State(string label) => $"*{Escape(label)}*";

    internal override void Header(params string[] labels)
    {
        writer.WriteLine($"| {string.Join(" | ", labels.Select(Escape))} |");
        writer.WriteLine($"| {string.Join(" | ", Enumerable.Repeat("---", labels.Length))} |");
    }

    internal override void Row(string name, params string[] values) =>
        writer.WriteLine($"| {name} | {string.Join(" | ", values)} |");

    internal override void ListItem(int depth, string name, string value) =>
        writer.WriteLine($"{new string(' ', 2 * depth)}- {name} — {value}");

    internal override void Heading(string text)
    {
        if (separate) writer.WriteLine();
        writer.WriteLine($"### {Escape(text)}");
        writer.WriteLine();
        separate = false;
    }

    internal override void Note(string text)
    {
        if (separate) writer.WriteLine();
        writer.WriteLine(Escape(text));
        separate = true;
    }

    internal override void End() => separate = true;
}

internal sealed class HtmlReportWriter(TextWriter writer) : ReportWriter
{
    private int listDepth = -1;
    private bool table;

    internal override string Escape(string text) => WebUtility.HtmlEncode(text).ReplaceLineEndings("<br />");
    internal override string State(string label) => $"<em>{Escape(label)}</em>";

    internal override void Header(params string[] labels)
    {
        writer.Write("<table><thead><tr>");
        foreach (var label in labels) writer.Write($"<th scope=\"col\">{Escape(label)}</th>");
        writer.WriteLine("</tr></thead><tbody>");
        table = true;
    }

    internal override void Row(string name, params string[] values)
    {
        writer.Write($"<tr><th scope=\"row\">{name}</th>");
        foreach (var value in values) writer.Write($"<td>{value}</td>");
        writer.WriteLine("</tr>");
    }

    internal override void ListItem(int depth, string name, string value)
    {
        if (depth > listDepth) writer.Write("<ul>");
        else
        {
            while (listDepth > depth)
            {
                writer.Write("</li></ul>");
                listDepth--;
            }
            writer.Write("</li>");
        }
        writer.Write($"<li>{name} — {value}");
        listDepth = depth;
    }

    internal override void Heading(string text) => writer.WriteLine($"<h3>{Escape(text)}</h3>");
    internal override void Note(string text) => writer.WriteLine($"<p>{Escape(text)}</p>");

    internal override void End()
    {
        if (table) writer.WriteLine("</tbody></table>");
        table = false;
        while (listDepth >= 0)
        {
            writer.WriteLine("</li></ul>");
            listDepth--;
        }
    }
}
