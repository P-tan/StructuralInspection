using System.Collections.Immutable;

namespace StructuralInspection;

// An ordered sequence of released snapshots is the authority. A removed ID
// stays reserved even after its old release is no longer supported. This
// reports reappearance, not whether a deletion has been authorized.
internal static class CatalogIdHistory
{
    internal sealed record Reuse(string FieldId,int SnapshotIndex);

    internal static ImmutableArray<Reuse> FindReusedIds(
        IReadOnlyList<CatalogManifest> released,CatalogManifest candidate)
    {
        ArgumentNullException.ThrowIfNull(released);
        ArgumentNullException.ThrowIfNull(candidate);
        var result=ImmutableArray.CreateBuilder<Reuse>();
        var retired=new HashSet<string>(StringComparer.Ordinal);
        var previous=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<=released.Count;i++)
        {
            var snapshot=i==released.Count?candidate:released[i];
            ArgumentNullException.ThrowIfNull(snapshot);
            if(!StringComparer.Ordinal.Equals(candidate.CatalogId,snapshot.CatalogId))
                throw new ArgumentException("Mixed catalog history.",nameof(released));
            var current=snapshot.Fields.Select(f=>f.Id).ToHashSet(StringComparer.Ordinal);
            retired.UnionWith(previous.Except(current));
            foreach(var id in current.Intersect(retired).Except(previous).Order(StringComparer.Ordinal))
                result.Add(new(id,i));
            previous=current;
        }
        return result.ToImmutable();
    }
}
