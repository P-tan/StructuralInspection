using Xunit;

namespace StructuralInspection.Tests;

// Test-only candidate for explicit migration, not runtime alias resolution.
// Source/target must have the same declared value and binding contracts.
// Scope, codec, type and semantic changes require an application migration.
public sealed class V4ReferenceMigrationProbeTests
{
    private static IReadOnlyDictionary<string,string> Validate(CatalogManifest old,CatalogManifest current,
        IReadOnlyDictionary<string,string> requested)
    {
        if(old.CatalogId!=current.CatalogId)throw new ArgumentException("Catalog identity changed.");
        var source=old.Fields.ToDictionary(f=>f.Id,StringComparer.Ordinal);
        var target=current.Fields.ToDictionary(f=>f.Id,StringComparer.Ordinal);
        var mapped=new Dictionary<string,string>(StringComparer.Ordinal);
        var used=new HashSet<string>(StringComparer.Ordinal);
        foreach(var (from,to) in requested)
        {
            if(!source.TryGetValue(from,out var a)||target.ContainsKey(from)||
                !target.TryGetValue(to,out var b)||source.ContainsKey(to)||!used.Add(to))
                throw new ArgumentException("Ambiguous or invalid migration.");
            if(a.Value!=b.Value||!a.Scopes.SequenceEqual(b.Scopes))
                throw new ArgumentException("Value or binding contract changed.");
            mapped.Add(from,to);
        }
        return mapped;
    }

    private static CatalogManifest Manifest(params CatalogFieldContract[] fields)=>new("method",[..fields]);
    private static CatalogFieldContract Field(string id,string? unit=null,params CatalogScopeContract[] scopes)
        =>new(id,new("double",false,meaningId:"area-v1",unitId:unit),[..scopes]);

    [Fact]
    public void Explicit_migration_does_not_make_original_manifest_implicitly_compatible()
    {
        var old=Manifest(Field("old"));
        var current=Manifest(Field("new"));
        var requested=new Dictionary<string,string>{{"old","new"}};
        var migration=Validate(old,current,requested);
        requested.Clear();
        Assert.Equal("new",migration["old"]);
        Assert.Equal(CatalogManifest.DifferenceKind.MissingField,Assert.Single(old.CheckCompatibility(current)).Kind);
        Assert.Empty(Validate(old,current,new Dictionary<string,string>()));
    }

    [Fact]
    public void Incompatible_contracts_unknown_or_ambiguous_ids_and_chains_are_rejected()
    {
        var scope=new CatalogScopeContract("rows",CatalogKind.KeyedSequence,new("string","ordinal","string",1));
        var old=Manifest(Field("old","mAU*s",scope),Field("other","mAU*s",scope));
        var current=Manifest(Field("new","mAU*s",scope));
        Dictionary<string,string> Rename(string from,string to)=>new(){{from,to}};
        Assert.Throws<ArgumentException>(()=>Validate(old,current,Rename("missing","new")));
        Assert.Throws<ArgumentException>(()=>Validate(old,current,Rename("old","missing")));
        Assert.Throws<ArgumentException>(()=>Validate(old,current,new Dictionary<string,string>{{"old","new"},{"other","new"}}));
        Assert.Throws<ArgumentException>(()=>Validate(old,Manifest(Field("old","mAU*s",scope),Field("new","mAU*s",scope)),Rename("old","new")));
        Assert.Throws<ArgumentException>(()=>Validate(old,Manifest(Field("new","AU*s",scope)),Rename("old","new")));
        Assert.Throws<ArgumentException>(()=>Validate(old,Manifest(Field("new","mAU*s",scope with {Id="peaks"})),Rename("old","new")));
        Assert.Throws<ArgumentException>(()=>Validate(old,Manifest(Field("new","mAU*s",scope with {Key=new("string","ordinal","string",2)})),Rename("old","new")));
        Assert.Throws<ArgumentException>(()=>Validate(old,Manifest(Field("other","mAU*s",scope)),Rename("old","other")));
    }
}
