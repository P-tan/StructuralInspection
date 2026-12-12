using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4MarkdownCellEncodingTests
{
    [Theory]
    [InlineData("a|b\n<script>&`*\\","a&#124;b<br>&#60;script&#62;&#38;&#96;&#42;&#92;")]
    [InlineData("*Missing*","&#42;Missing&#42;")]
    [InlineData("a\r\nb\rc\nd","a<br>b<br>c<br>d")]
    [InlineData(" [x](y) ","&#32;&#91;x&#93;(y)&#32;")]
    [InlineData("  ","&#32;&#32;")]
    [InlineData("日本語😀","日本語😀")]
    [InlineData("&#124;","&#38;#124;")]
    [InlineData("a\tb","a&#9;b")]
    [InlineData("a &x\r\ny\u0085z ~ ", "a &#38;x<br>y&#133;z &#126;&#32;")]
    [InlineData("","")]
    public void Text_cannot_create_table_delimiters_raw_HTML_or_renderer_status_markup(string value,string expected)
        =>Assert.Equal(expected,MarkdownCellEncoding.Escape(value));

    [Fact]
    public void Null_is_not_an_empty_string()
        =>Assert.Throws<ArgumentNullException>(()=>MarkdownCellEncoding.Escape(null!));
}
