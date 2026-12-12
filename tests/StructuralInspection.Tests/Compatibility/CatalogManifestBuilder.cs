using System.Collections.Immutable;

namespace StructuralInspection;

internal static class CatalogManifestBuilder
{
    // Contract identifiers are application-declared; a CLR type name or the
    // runtime hash of a comparer is not a persistent semantic identifier.
    internal static CatalogManifest CreateManifest<TSource>(this CatalogPlan<TSource> plan, string catalogId,
        Func<CatalogPlan<TSource>.Definition,CatalogValueContract> valueContract,
        Func<CatalogPlan<TSource>.Step,CatalogKeyContract> keyContract)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        ArgumentNullException.ThrowIfNull(valueContract);
        ArgumentNullException.ThrowIfNull(keyContract);
        var scopes=new Dictionary<string,CatalogScopeContract>(StringComparer.Ordinal);
        var result=ImmutableArray.CreateBuilder<CatalogFieldContract>(plan.Fields.Count);
        foreach(var definition in plan.Fields.OrderBy(f=>f.Id,StringComparer.Ordinal))
        {
            var repeated=ImmutableArray.CreateBuilder<CatalogScopeContract>();
            foreach(var step in definition.Steps)
            {
                if(step.Scope is not {} id)continue;
                if(!scopes.TryGetValue(id,out var scope))
                {
                    var key=step.KeyType is null?null:keyContract(step);
                    if(step.KeyType is not null && key is null)
                        throw new ArgumentException("Keyed scope requires an explicit key contract.");
                    scope=new(id,step.Kind,key);
                    scopes.Add(id,scope);
                }
                repeated.Add(scope);
            }
            var value=definition.Variant?.Contract??valueContract(definition)??throw new ArgumentException("Missing value contract.");
            if (definition.Policy?.ExplicitId is { } comparisonId)
            {
                if (value.ComparisonId is not null && value.ComparisonId != comparisonId)
                    throw new ArgumentException($"Conflicting comparison contracts for field '{definition.Id}'.");
                value = value with { ComparisonId = comparisonId };
            }
            result.Add(new(definition.Id,value,repeated.ToImmutable()));
        }
        return new(catalogId,result.MoveToImmutable());
    }
}
