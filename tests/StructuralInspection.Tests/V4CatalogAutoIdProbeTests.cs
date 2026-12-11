using System.Reflection;
using System.Text;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public sealed class V4CatalogAutoIdProbeTests
{
    private sealed record Definition(string Id, string? Parent, string Kind,
        Type DeclaredType, Type? KeyType, string[] Scopes);

    // Strict UTF-8: do not replace malformed surrogate pairs or normalize
    // Unicode, since different member IDs must remain distinguishable.
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static string Encode(string member)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        var result = new StringBuilder();
        foreach (byte b in Utf8.GetBytes(member))
        {
            if (b is >= (byte)'A' and <= (byte)'Z' or
                >= (byte)'a' and <= (byte)'z' or
                >= (byte)'0' and <= (byte)'9' or
                (byte)'.' or (byte)'_' or (byte)'~' or (byte)'-')
                result.Append((char)b);
            else
                result.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        }
        return result.ToString();
    }

    // Test-only compiler for the declared metadata of #155.
    // It does not inspect an instance or choose runtime decomposition.
    // Initial finite-schema rule: reject active-path recursion explicitly.
    // Reused types in disjoint branches are valid.
    private static IReadOnlyList<Definition> Compile(CatalogProbeShape root)
    {
        if (root.Kind != "object")
            throw new NotSupportedException("Root collection/scalar is not covered by this spike.");
        var result = new List<Definition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var active = new HashSet<Type> { root.DeclaredType };
        foreach (var member in root.Members)
            Visit(member.Shape(), "m:" + Encode(member.Id), null, []);
        return result;

        void Add(string path, string? parent, string kind, Type type, Type? keyType, string[] scopes)
        {
            string id = "auto:" + path;
            if (!ids.Add(id)) throw new ArgumentException("Duplicate catalog ID.");
            result.Add(new(id,parent,kind,type,keyType,scopes));
        }

        void Visit(CatalogProbeShape shape, string path, string? parent, string[] scopes)
        {
            string id = "auto:" + path;
            if (shape.Kind == "scalar")
            {
                Add(path,parent,"scalar",shape.DeclaredType,null,scopes);
                return;
            }
            if (!active.Add(shape.DeclaredType))
                throw new NotSupportedException("Recursive catalog path: " + id);
            try
            {
                switch (shape.Kind)
                {
                    case "object":
                        Add(path,parent,"group",shape.DeclaredType,null,scopes);
                        foreach(var member in shape.Members)
                            Visit(member.Shape(),path+"/m:"+Encode(member.Id),id,scopes);
                        break;
                    case "sequence":
                    case "keyed-sequence":
                    case "map":
                    case "set":
                        Add(path,parent,shape.Kind,shape.DeclaredType,shape.KeyType,scopes);
                        string[] childScopes = [..scopes,id];
                        if (shape.Kind == "map")
                            Add(path+"/k",id,"scalar",shape.KeyType!,null,childScopes);
                        Visit(shape.Element!(),path+"/e",id,childScopes);
                        break;
                    default:
                        throw new NotSupportedException("Unsupported declared shape: " + id);
                }
            }
            finally { active.Remove(shape.DeclaredType); }
        }
    }

    private static CatalogProbeShape GeneratedRoot<T>()
    {
        // Test harness only. No product reflection API is proposed.
        var storage = typeof(GeneratedInspectionExtensions)
            .GetNestedType("ConfiguredSchemas", BindingFlags.NonPublic)!;
        var descriptorField = Assert.Single(storage.GetFields(BindingFlags.Static | BindingFlags.NonPublic),
            f=>f.FieldType == typeof(GeneratedSchema<T>));
        return Assert.IsType<GeneratedSchema<T>>(descriptorField.GetValue(null)).DescribeForCatalogProbe();
    }

    [Fact]
    public void Actual_generated_schema_compiles_paths_and_repeat_scopes_without_reading_data()
    {
        var entries = Compile(GeneratedRoot<CatalogMetadataProbeRoot>());
        var peakArea = Assert.Single(entries,e=>e.Id=="auto:m:Peaks/e/m:area");
        Assert.Equal("auto:m:Peaks/e",peakArea.Parent);
        Assert.Equal(typeof(double),peakArea.DeclaredType);
        Assert.Equal(new[]{"auto:m:Peaks"},peakArea.Scopes);
        var mapArea = Assert.Single(entries,e=>e.Id=="auto:m:Map/e/m:area");
        Assert.Equal(new[]{"auto:m:Map"},mapArea.Scopes);
        var mapKey = Assert.Single(entries,e=>e.Id=="auto:m:Map/k");
        Assert.Equal(typeof(string),mapKey.DeclaredType);
        Assert.Equal("auto:m:Map",mapKey.Parent);
        Assert.Equal(typeof(double),Assert.Single(entries,e=>e.Id=="auto:m:Signal/e").DeclaredType);
        Assert.Equal(typeof(int),Assert.Single(entries,e=>e.Id=="auto:m:Set/e").DeclaredType);
        Assert.Equal(entries.Count,entries.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count());
        var orderedIds=entries.Select(e=>e.Id).ToList();
        Assert.All(entries.Where(e=>e.Parent is not null),e=>
            Assert.True(orderedIds.IndexOf(e.Parent!)<orderedIds.IndexOf(e.Id)));
        Assert.Equal(orderedIds,Compile(GeneratedRoot<CatalogMetadataProbeRoot>()).Select(e=>e.Id));
    }

    [Theory]
    [InlineData("a/b","a%2Fb")]
    [InlineData("a%b","a%25b")]
    [InlineData("m:x","m%3Ax")]
    [InlineData("e","e")]
    [InlineData("面積","%E9%9D%A2%E7%A9%8D")]
    [InlineData("a b","a%20b")]
    [InlineData("a._~-9Z","a._~-9Z")]
    public void Encoding_is_tag_safe_and_deterministic(string input,string expected)
        => Assert.Equal(expected,Encode(input));

    [Fact]
    public void Encoding_preserves_ordinal_identity_and_rejects_invalid_utf16()
    {
        Assert.NotEqual(Encode("é"),Encode("e\u0301"));
        Assert.NotEqual(Encode("A"),Encode("a"));
        Assert.NotEqual(Encode("a/b"),Encode("a%2Fb"));
        Assert.Throws<EncoderFallbackException>(()=>Encode(new string((char)0xD800,1)));
    }

    [Fact]
    public void Invalid_duplicate_and_recursive_paths_fail_explicitly()
    {
        static CatalogProbeShape Scalar() => new(typeof(int),"scalar",[],null,null);
        var duplicate = new CatalogProbeShape(typeof(V4CatalogAutoIdProbeTests),"object",
            [new("x",Scalar),new("x",Scalar)],null,null);
        Assert.Throws<ArgumentException>(()=>Compile(duplicate));
        CatalogProbeShape Recursive() => new(typeof(V4CatalogAutoIdProbeTests),"object",
            [new("self",Recursive)],null,null);
        Assert.Throws<NotSupportedException>(()=>Compile(Recursive()));
    }
}
