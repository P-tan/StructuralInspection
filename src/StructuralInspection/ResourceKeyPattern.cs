using System;
using System.Text;

namespace StructuralInspection;

// Linked into the generator; the two backends use the same deterministic parser.
internal static class ResourceKeyPattern
{
    internal const string Default = "{Type}_{Member}";

    internal static string Expand(string? pattern, string type, string member, string ns)
    {
        if (pattern is null || string.IsNullOrWhiteSpace(pattern))
            throw new ArgumentException("Resource key pattern must not be empty.");
        var result = new StringBuilder();
        for (int i = 0; i < pattern.Length; i++)
        {
            char ch = pattern[i];
            if (ch == '}') throw new ArgumentException("Unexpected closing brace in resource key pattern.");
            if (ch != '{') { result.Append(ch); continue; }
            int end = pattern.IndexOf('}', i + 1);
            if (end < 0) throw new ArgumentException("Unclosed resource key token.");
            var token = pattern.Substring(i + 1, end - i - 1);
            result.Append(token switch
            {
                "Type" => type,
                "Member" => member,
                "Namespace" => ns.Replace('.', '_'),
                _ => throw new ArgumentException("Unknown resource key token: " + token)
            });
            i = end;
        }
        var key = result.ToString();
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Expanded resource key must not be empty.");
        return key;
    }
}
