using System.Buffers;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;

namespace StructuralInspection;

// Deterministic, versioned test-baseline representation. No CLR type names,
// reflection-based serializer or application settings are required.
// This internal format is not yet the public persistent reference contract.
internal static class CatalogManifestSnapshot
{
    internal static string Write(CatalogManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var buffer=new ArrayBufferWriter<byte>();
        using(var writer=new Utf8JsonWriter(buffer,new JsonWriterOptions {Indented=true}))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion",2);
            writer.WriteString("catalogId",manifest.CatalogId);
            writer.WriteStartArray("fields");
            foreach(var field in manifest.Fields.OrderBy(f=>f.Id,StringComparer.Ordinal))
            {
                writer.WriteStartObject();
                writer.WriteString("id",field.Id);
                writer.WriteStartObject("value");
                writer.WriteString("typeId",field.Value.Id);
                writer.WriteBoolean("nullable",field.Value.Nullable);
                writer.WriteBoolean("storageNullable",field.Value.StorageNullable);
                writer.WriteString("meaningId",field.Value.MeaningId);
                writer.WriteString("unitId",field.Value.UnitId);
                writer.WriteString("comparisonId",field.Value.ComparisonId);
                writer.WriteStartArray("variants");
                foreach(var variant in field.Value.VariantContracts)writer.WriteStringValue(variant);
                writer.WriteEndArray();
                writer.WriteEndObject();
                writer.WriteStartArray("scopes");
                foreach(var scope in field.Scopes)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id",scope.Id);
                    writer.WriteString("kind",KindId(scope.Kind));
                    writer.WritePropertyName("key");
                    if(scope.Key is not {} key)writer.WriteNullValue();
                    else
                    {
                        writer.WriteStartObject();
                        writer.WriteString("typeId",key.TypeId);
                        writer.WriteString("comparisonId",key.ComparisonId);
                        writer.WriteString("codecId",key.CodecId);
                        if(key.CodecVersion is {} version)writer.WriteNumber("codecVersion",version);
                        else writer.WriteNull("codecVersion");
                        writer.WriteEndObject();
                    }
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan)+"\n";
    }

    internal static CatalogManifest Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object)throw new FormatException("Expected manifest object.");
        if(!root.TryGetProperty("formatVersion",out var version)||version.ValueKind!=JsonValueKind.Number||
            !version.TryGetInt32(out int n)||n is not (1 or 2))
            throw new NotSupportedException("Unknown manifest format version.");
        RequireProperties(root,"formatVersion","catalogId","fields");
        var fields=ImmutableArray.CreateBuilder<CatalogFieldContract>();
        var knownScopes=new Dictionary<string,CatalogScopeContract>(StringComparer.Ordinal);
        foreach(var field in root.GetProperty("fields").EnumerateArray())
        {
            RequireProperties(field,"id","value","scopes");
            var value=field.GetProperty("value");
            if(n==1)RequireProperties(value,"typeId","nullable","storageNullable","meaningId","unitId","variants");
            else RequireProperties(value,"typeId","nullable","storageNullable","meaningId","unitId","comparisonId","variants");
            var contract=new CatalogValueContract(RequiredString(value,"typeId"),
                value.GetProperty("nullable").GetBoolean(),
                value.GetProperty("variants").EnumerateArray().Select(v=>v.GetString()??throw new FormatException("Null variant.")),
                value.GetProperty("storageNullable").GetBoolean(),
                value.GetProperty("meaningId").GetString(),value.GetProperty("unitId").GetString(),
                n==1?null:value.GetProperty("comparisonId").GetString());
            var scopes=ImmutableArray.CreateBuilder<CatalogScopeContract>();
            var scopeIds=new HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in field.GetProperty("scopes").EnumerateArray())
            {
                RequireProperties(entry,"id","kind","key");
                var id=RequiredString(entry,"id");
                var kind=ParseKind(RequiredString(entry,"kind"));
                var keyElement=entry.GetProperty("key");
                CatalogKeyContract? key=null;
                if(keyElement.ValueKind!=JsonValueKind.Null)
                {
                    RequireProperties(keyElement,"typeId","comparisonId","codecId","codecVersion");
                    var codecVersion=keyElement.GetProperty("codecVersion");
                    key=new(RequiredString(keyElement,"typeId"),RequiredString(keyElement,"comparisonId"),
                        keyElement.GetProperty("codecId").GetString(),
                        codecVersion.ValueKind==JsonValueKind.Null?null:codecVersion.GetInt32());
                }
                if((kind!=CatalogKind.Sequence)!=(key is not null))
                    throw new FormatException("Scope kind and key contract disagree.");
                if(!scopeIds.Add(id))throw new FormatException("Repeated scope ID in one field.");
                var scope=new CatalogScopeContract(id,kind,key);
                if(knownScopes.TryGetValue(id,out var previous)&&previous!=scope)
                    throw new FormatException("Inconsistent scope contract.");
                knownScopes[id]=scope;
                scopes.Add(scope);
            }
            fields.Add(new(RequiredString(field,"id"),contract,scopes.ToImmutable()));
        }
        return new(RequiredString(root,"catalogId"),fields.ToImmutable());
    }

    private static void RequireProperties(JsonElement value,params string[] properties)
    {
        if(value.ValueKind!=JsonValueKind.Object)throw new FormatException("Expected object.");
        var expected=new HashSet<string>(properties,StringComparer.Ordinal);
        foreach(var property in value.EnumerateObject())
            if(!expected.Remove(property.Name))throw new FormatException("Unexpected or duplicate property: "+property.Name);
        if(expected.Count!=0)throw new FormatException("Missing manifest properties.");
    }

    private static string RequiredString(JsonElement element,string name)
    {
        var value=element.GetProperty(name).GetString();
        if(string.IsNullOrWhiteSpace(value))throw new FormatException("Missing "+name);
        return value;
    }

    private static string KindId(CatalogKind kind)=>kind switch
    {
        CatalogKind.Sequence=>"sequence",CatalogKind.KeyedSequence=>"keyed-sequence",
        CatalogKind.Map=>"map",CatalogKind.Set=>"set",
        _=>throw new NotSupportedException("Unknown repeat kind.")
    };
    private static CatalogKind ParseKind(string kind)=>kind switch
    {
        "sequence"=>CatalogKind.Sequence,"keyed-sequence"=>CatalogKind.KeyedSequence,
        "map"=>CatalogKind.Map,"set"=>CatalogKind.Set,
        _=>throw new NotSupportedException("Unknown repeat kind.")
    };
}
