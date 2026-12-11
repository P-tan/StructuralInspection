using System.Globalization;
using System.Text;

namespace StructuralInspection;

// User-provided text is data, not Markdown syntax. Only the renderer may
// introduce markup such as status indicators or an explicit cell line break.
internal static class MarkdownCellEncoding
{
    internal static string Escape(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result=new StringBuilder(text.Length);
        int first=0,last=text.Length-1;
        while(first<text.Length&&text[first]==' ')first++;
        while(last>=first&&text[last]==' ')last--;
        for(int i=0;i<text.Length;i++)
        {
            char ch=text[i];
            if(ch=='\r'||ch=='\n')
            {
                if(ch=='\r'&&i+1<text.Length&&text[i+1]=='\n')i++;
                result.Append("<br>");
            }
            else if(ch is '&' or '<' or '>' or '|' or '\\' or '`' or '*' or '_' or '[' or ']' or '~' or '!' ||
                ch==' '&&(i<first||i>last))
            {
                result.Append("&#").Append(((int)ch).ToString(CultureInfo.InvariantCulture)).Append(';');
            }
            else if(char.IsControl(ch))
                result.Append("&#").Append(((int)ch).ToString(CultureInfo.InvariantCulture)).Append(';');
            else result.Append(ch);
        }
        return result.ToString();
    }
}
