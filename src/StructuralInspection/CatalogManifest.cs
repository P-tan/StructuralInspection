using System.Collections.Immutable;

namespace StructuralInspection;

// Internal manifest candidate. Stable contract identifiers are supplied by
// the owner of the logical schema; this does not infer semantic equivalence.
internal sealed record CatalogValueContract
{
    internal string Id {get;}
    // Nullability of the basic value and of the containing storage are
    // distinct for explicit value variants. For an ordinary scalar they coincide.
    internal bool Nullable {get;}
    internal bool StorageNullable {get;}
    internal string? MeaningId {get;}
    internal string? UnitId {get;}
    // Null means undeclared, not necessarily the default comparer.
    internal string? ComparisonId
    {
        get;
        init
        {
            if (value is not null) ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value;
        }
    }
    // Stable semantic IDs describe allowed value cases and their payload
    // contracts, not CLR subtype names or presentation labels.
    internal InspectionArray<string> VariantContracts {get;}
    internal CatalogValueContract(string id,bool nullable,IEnumerable<string>? variantContracts=null,bool? storageNullable=null,string? meaningId=null,string? unitId=null,string? comparisonId=null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id=id;
        Nullable=nullable;
        StorageNullable=storageNullable??nullable;
        if(meaningId is not null)ArgumentException.ThrowIfNullOrWhiteSpace(meaningId);
        if(unitId is not null)ArgumentException.ThrowIfNullOrWhiteSpace(unitId);
        MeaningId=meaningId;
        UnitId=unitId;
        ComparisonId=comparisonId;
        var variants=(variantContracts??["value-v1"]).ToImmutableArray();
        if(variants.IsEmpty)throw new ArgumentException("At least one value variant is required.",nameof(variantContracts));
        foreach(var variant in variants)ArgumentException.ThrowIfNullOrWhiteSpace(variant,nameof(variantContracts));
        if(variants.Distinct(StringComparer.Ordinal).Count()!=variants.Length)
            throw new ArgumentException("Duplicate value variant contract.",nameof(variantContracts));
        // Set semantics and value equality independent of registration order.
        VariantContracts=new(variants.Sort(StringComparer.Ordinal));
    }
}

internal sealed record CatalogKeyContract
{
    internal string TypeId {get;}
    internal string ComparisonId {get;}
    internal string? CodecId {get;}
    internal int? CodecVersion {get;}
    internal CatalogKeyContract(string typeId,string comparisonId,string? codecId,int? codecVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(comparisonId);
        if((codecId is null)!=(codecVersion is null))
            throw new ArgumentException("Codec identity and version must both be present or absent.");
        if(codecId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(codecId);
            if(codecVersion is <1)throw new ArgumentOutOfRangeException(nameof(codecVersion));
        }
        TypeId=typeId; ComparisonId=comparisonId; CodecId=codecId; CodecVersion=codecVersion;
    }
}

internal sealed record CatalogScopeContract(string Id,CatalogKind Kind,CatalogKeyContract? Key);
internal sealed record CatalogFieldContract(string Id,CatalogValueContract Value,ImmutableArray<CatalogScopeContract> Scopes);

internal sealed class CatalogManifest
{
    internal string CatalogId {get;}
    internal ImmutableArray<CatalogFieldContract> Fields {get;}
    private readonly Dictionary<string,CatalogFieldContract> index;

    internal CatalogManifest(string catalogId,ImmutableArray<CatalogFieldContract> fields)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        if(fields.IsDefault)throw new ArgumentException("Missing fields.");
        CatalogId=catalogId;
        Fields=fields;
        index=fields.ToDictionary(x=>x.Id,StringComparer.Ordinal);
    }

    internal enum DifferenceKind { CatalogIdentity, MissingField, ValueContract, ScopeContract }
    internal sealed record Difference(DifferenceKind Kind,string? Field);

    // Additions are compatible with fixed leaf selections. Display labels
    // and physical getter paths are deliberately outside this contract.
    internal ImmutableArray<Difference> CheckCompatibility(CatalogManifest candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if(!StringComparer.Ordinal.Equals(CatalogId,candidate.CatalogId))
            return [new(DifferenceKind.CatalogIdentity,null)];
        var errors=ImmutableArray.CreateBuilder<Difference>();
        foreach(var old in Fields)
        {
            if(!candidate.index.TryGetValue(old.Id,out var current))
            {
                errors.Add(new(DifferenceKind.MissingField,old.Id));
                continue;
            }
            if(old.Value!=current.Value)errors.Add(new(DifferenceKind.ValueContract,old.Id));
            if(!old.Scopes.SequenceEqual(current.Scopes))
                errors.Add(new(DifferenceKind.ScopeContract,old.Id));
        }
        return errors.ToImmutable();
    }
}
