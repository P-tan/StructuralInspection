using System.Globalization;
using System.Text;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only experiment: use existing comparison row alignment and distinguish
// hidden original values from missing data without invoking hidden formatters.
public sealed class V4MarkdownRendererProbeTests
{
    private static string Escape(string text)
    {
        var result=new StringBuilder();
        foreach(char ch in text)
        {
            // Encode GFM metacharacters and HTML-sensitive content as entities.
            // Newlines are explicit line breaks inside table cells.
            if(ch=='\n')result.Append("<br>");
            else if(ch=='\r')continue;
            else if(ch is '&' or '<' or '>' or '|' or '\\' or '`' or '*' or '_' or '[' or ']' or '~' or '!') 
                result.Append("&#").Append(((int)ch).ToString(CultureInfo.InvariantCulture)).Append(';');
            else result.Append(ch);
        }
        return result.ToString();
    }

    private static string Cell(ProjectedNode? row,InspectionNode? original,PresentationContext context,
        PresentationConfiguration? configuration)
        => row is null?original is null?"*Missing*":"*Not projected*":
            row.Origin.Node is InspectionNode.Scalar {Value:null}?"*Null*":
            row.GetDisplayValue(context,configuration) is {} text
                ? text.Length==0?"*Empty*":Escape(text)
                : "*Group*";

    [Fact]
    public void Markdown_cell_escapes_content_without_creating_columns_or_raw_html()
    {
        Assert.Equal("a&#124;b<br>&#60;script&#62;&#38;&#96;&#42;&#92;",Escape("a|b\n<script>&`*\\"));
        Assert.Equal("&#42;Missing&#42;",Escape("*Missing*"));
        Assert.Equal("x<br>y",Escape("x\r\ny"));
    }

    [Fact]
    public void Hidden_original_is_not_missing_and_its_formatter_is_not_invoked()
    {
        var comparison=new V3PresentationSample(1.01).Compare(new V3PresentationSample(1.02));
        var builder=ProjectionConfiguration.CreateBuilder();
        builder.For<V3PresentationSample>().Member(x=>x.Signal).Ignore();
        var projected=comparison.Project(builder.Build(),null);
        var row=Assert.Single(projected.EnumerateRows(),r=>r.AfterDepth==1);
        var context=PresentationContext.ForCulture(CultureInfo.InvariantCulture);
        int calls=0;
        var presentation=PresentationConfiguration.CreateBuilder();
        presentation.For<double>().Formatter((_,_)=>{calls++;return "a|b";});
        var rules=presentation.Build();
        Assert.Equal("*Not projected*",Cell(row.Before,row.After!.Source.Before,context,rules));
        Assert.Equal(0,calls);
        Assert.Equal("a&#124;b",Cell(row.After,row.After.Source.After,context,rules));
        Assert.Equal(1,calls);
        Assert.Equal("*Missing*",Cell(null,null,context,rules));
        Assert.Equal(1,calls);
    }
}
