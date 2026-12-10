using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace StructuralInspection.Tests;

// Test-only fixtures. Neither these types nor their JSON layout define the
// public product contract. An application can embed the reference document.
public sealed class V4CatalogPersistenceProbeTests
{
    private sealed record CatalogId
    {
        public CatalogId(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            Value = value;
        }
        public string Value { get; }
    }

    private sealed record FieldId
    {
        public FieldId(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            Value = value;
        }
        public string Value { get; }
    }

    private sealed record FieldReference(CatalogId CatalogId, FieldId FieldId);
    private sealed record KeyToken(string CodecId, int Version, string Payload);
    private sealed record Binding(FieldReference Scope, string Kind, KeyToken? Key);
    private sealed record Selection(FieldReference Field, ImmutableArray<Binding> Bindings);
    private sealed record Document(int FormatVersion, ImmutableArray<Selection> Fields);

    private sealed record ScopeContract(
        FieldReference Reference, string Kind, string KeyContract,
        string CodecId, int CodecVersion, string ComparisonContract);
    private sealed record FieldContract(
        FieldReference Reference, string ValueContract,
        bool Nullable, ImmutableArray<ScopeContract> Scopes,
        string DisplayName, string MappingPath);
    private sealed record Diagnostic(FieldReference Field, string Code);

    private static FieldReference Ref(string catalog, string field)
        => new(new(catalog), new(field));

    private static readonly FieldReference Area = Ref("analysis-method", "peak.area");
    private static readonly FieldReference Score = Ref("peak-quality", "peak.area");
    private static readonly FieldReference Peaks = Ref("analysis-method", "peaks");
    private static readonly ScopeContract Scope =
        new(Peaks, "keyed-sequence", "int32", "int32", 1, "ordinal-int32-v1");

    private static FieldContract Contract(FieldReference field)
        => new(field, "float64", false, [Scope], "Area", "Peaks.Area");

    // Simple comparison of two immutable contract manifests. Exact IDs are
    // sufficient for this spike; migration/alias is intentionally not inferred.
    private static ImmutableArray<Diagnostic> Check(
        IEnumerable<FieldContract> baseline, IEnumerable<FieldContract> candidate)
    {
        var current = candidate.ToDictionary(f=>f.Reference);
        var result = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (var old in baseline)
        {
            if (!current.TryGetValue(old.Reference, out var next))
            {
                result.Add(new(old.Reference, "missing-field"));
                continue;
            }
            if (old.ValueContract != next.ValueContract || old.Nullable != next.Nullable)
                result.Add(new(old.Reference, "value-contract"));
            if (!old.Scopes.SequenceEqual(next.Scopes))
                result.Add(new(old.Reference, "scope-contract"));
        }
        return result.ToImmutable();
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    // Decode only after checking the envelope. Reject unknown versions,
    // members, discriminators and references instead of silently rewriting.
    private static Document Read(string json)
    {
        using var raw = JsonDocument.Parse(json);
        if (raw.RootElement.GetProperty("formatVersion").GetInt32() != 1)
            throw new NotSupportedException("Unknown format version.");
        var document = JsonSerializer.Deserialize<Document>(json, Json)
            ?? throw new JsonException("Missing document.");
        if (document.Fields.IsDefault)
            throw new JsonException("Missing fields.");
        foreach (var selection in document.Fields)
        {
            if (selection.Field is null || selection.Field.CatalogId is null ||
                selection.Field.FieldId is null || selection.Bindings.IsDefault)
                throw new JsonException("Invalid field reference.");
            foreach (var binding in selection.Bindings)
            {
                if (binding.Scope is null || binding.Scope.CatalogId is null ||
                    binding.Scope.FieldId is null)
                    throw new JsonException("Invalid scope.");
                if (binding.Kind != "all" && binding.Kind != "byKey")
                    throw new NotSupportedException("Unknown binding.");
                if (binding.Kind == "all" && binding.Key is not null ||
                    binding.Kind == "byKey" && binding.Key is null)
                    throw new JsonException("Invalid binding.");
            }
        }
        return document;
    }

    private static ImmutableArray<Diagnostic> Validate(
        Document document, IEnumerable<FieldContract> catalog)
    {
        var definitions = catalog.ToDictionary(f=>f.Reference);
        var errors = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (var selection in document.Fields)
        {
            if (!definitions.TryGetValue(selection.Field, out var field))
            {
                errors.Add(new(selection.Field, "unknown-field"));
                continue;
            }
            if (selection.Bindings.Length != field.Scopes.Length ||
                !selection.Bindings.Select(b=>b.Scope)
                    .SequenceEqual(field.Scopes.Select(s=>s.Reference)))
            {
                errors.Add(new(selection.Field, "scope"));
                continue;
            }
            for (int i = 0; i < selection.Bindings.Length; i++)
            {
                var key = selection.Bindings[i].Key;
                var scope = field.Scopes[i];
                if (key is not null &&
                    (key.CodecId != scope.CodecId || key.Version != scope.CodecVersion))
                    errors.Add(new(selection.Field, "codec"));
            }
        }
        return errors.ToImmutable();
    }

    [Fact]
    public void Persisted_references_round_trip_with_order_and_namespace()
    {
        var original = new Document(1,
        [
            new(Score, [new(Peaks, "all", null)]),
            new(Area, [new(Peaks, "byKey", new("int32", 1, "102"))])
        ]);
        var json = JsonSerializer.Serialize(original, Json);
        var restored = Read(json);
        Assert.Equal(Score, restored.Fields[0].Field);
        Assert.Equal(Area, restored.Fields[1].Field);
        Assert.NotEqual(Score, Area);
        Assert.Equal(original.Fields[1].Bindings.ToArray(), restored.Fields[1].Bindings.ToArray());
        Assert.Equal(json, JsonSerializer.Serialize(restored, Json));
        Assert.Empty(Validate(restored, [Contract(Area), Contract(Score)]));
    }

    [Fact]
    public void Fixed_selection_survives_addition_rename_and_mapping_change()
    {
        var baseline = Contract(Area);
        var moved = baseline with { DisplayName = "Peak area", MappingPath = "Results.Integral" };
        Assert.Empty(Check([baseline], [moved, Contract(Score)]));
        var saved = new Document(1, [new(Area, [new(Peaks, "all", null)])]);
        Assert.Empty(Validate(saved, [moved, Contract(Score)]));
        Assert.Single(saved.Fields);
    }

    [Fact]
    public void Removed_field_changed_value_and_scope_contract_are_detected()
    {
        var baseline = Contract(Area);
        Assert.Equal("missing-field", Assert.Single(Check([baseline], [Contract(Score)])).Code);
        Assert.Equal("value-contract", Assert.Single(Check([baseline],
            [baseline with { ValueContract = "decimal" }])).Code);
        Assert.Equal("value-contract", Assert.Single(Check([baseline],
            [baseline with { Nullable = true }])).Code);
        Assert.Equal("scope-contract", Assert.Single(Check([baseline],
            [baseline with { Scopes = [Scope with { CodecVersion = 2 }] }])).Code);
        Assert.Equal("scope-contract", Assert.Single(Check([baseline],
            [baseline with { Scopes = [Scope with { ComparisonContract = "other" }] }])).Code);
    }

    [Fact]
    public void Missing_plugin_unknown_codec_and_invalid_scope_are_distinct()
    {
        var missing = new Document(1, [new(Score, [new(Peaks, "all", null)])]);
        Assert.Equal("unknown-field", Assert.Single(Validate(missing, [Contract(Area)])).Code);
        var badCodec = new Document(1,
            [new(Area, [new(Peaks, "byKey", new("future-codec", 1, "102"))])]);
        Assert.Equal("codec", Assert.Single(Validate(badCodec, [Contract(Area)])).Code);
        var wrongScope = new Document(1, [new(Area, [new(Score, "all", null)])]);
        Assert.Equal("scope", Assert.Single(Validate(wrongScope, [Contract(Area)])).Code);
    }

    [Fact]
    public void Unknown_format_binding_and_member_are_not_silently_accepted()
    {
        var json = JsonSerializer.Serialize(
            new Document(1, [new(Area, [new(Peaks, "all", null)])]), Json);
        Assert.Throws<NotSupportedException>(()=>Read(
            json.Replace("\"formatVersion\":1", "\"formatVersion\":2", StringComparison.Ordinal)));
        Assert.Throws<NotSupportedException>(()=>Read(
            json.Replace("\"kind\":\"all\"", "\"kind\":\"future\"", StringComparison.Ordinal)));
        Assert.Throws<JsonException>(()=>Read(
            json.Replace("\"formatVersion\":1", "\"formatVersion\":1,\"future\":true", StringComparison.Ordinal)));
    }

    [Fact]
    public void Strong_ids_have_ordinal_value_equality_and_reject_empty()
    {
        Assert.Equal(Ref("a", "b"), Ref("a", "b"));
        Assert.NotEqual(Ref("a", "b"), Ref("A", "b"));
        Assert.NotEqual(Ref("a", "b"), Ref("a", "B"));
        Assert.Throws<ArgumentException>(()=>new FieldId(" "));
        Assert.Throws<ArgumentException>(()=>new CatalogId(""));
    }
}
