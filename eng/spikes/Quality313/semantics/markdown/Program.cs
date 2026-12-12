using StructuralInspection;
using System.Globalization;
using System.Text;
var scope = PresentationContext.ForCulture(CultureInfo.InvariantCulture);
string Escape(string s){
  var b=new StringBuilder();
  int i=0,j=s.Length-1;
  while(i<s.Length&&s[i]==' ')i++;
  while(j>=i&&s[j]==' ')j--;
  for(int k=0;k<s.Length;k++){
     char c=s[k];
     if(c=='\r'||c=='\n'){if(c=='\r'&&k+1<s.Length&&s[k+1]=='\n')k++;b.Append("<br>");}
     else if(char.IsControl(c)||"&<>|\\`*_[]~!".Contains(c)||c==' '&&(k<i||k>j)) b.Append($"&#{(int)c};");
     else b.Append(c);
  }
  return b.ToString();
}
int count=0;
const string alphabet=" !\u0001\t\r\n|\\*_[]~<>&`日本A";
foreach(char a in alphabet)foreach(char b in alphabet)foreach(char c in alphabet){
    string value=$"{a}{b}{c}";
    var view=new Doc("old").CompareStructure(new Doc(value)).Project();
    var s=view.RenderMarkdown(scope);
    if(!s.Contains($"| Value | old | {Escape(value)} | Modified |"))throw new Exception(s);
    using var m=new External();
    using var h=new External();
    view.WriteMarkdown(m,scope);
    view.WriteHtml(h,scope);
    if(m.ToString()!=s||h.ToString()!=view.RenderHtml(scope))throw new Exception("writer mismatch");
    count++;
}
Console.WriteLine("OK markdown count="+count);
[GenerateInspection]public partial record Doc(string Value);
public sealed class External:StringWriter{}
