using System.Collections.Immutable;
using System.Text;

namespace StructuralInspection;

// Metadata comes from the effective bound plan, not a second evaluator.
internal enum CatalogKind { Unsupported, Scalar, Object, Sequence, KeyedSequence, Map, Set }
internal sealed record CatalogMember(string Id, Func<CatalogShape> Shape);
internal sealed record CatalogShape(Type Type, CatalogKind Kind,
    IReadOnlyList<CatalogMember>? Members = null, Type? KeyType = null, Func<CatalogShape>? Element = null);

internal sealed class CatalogSelectionProbe
{
    internal abstract record Binding(string Scope)
    {
        internal sealed record All(string Scope) : Binding(Scope);
        internal sealed record ByIndex(string Scope, int Index) : Binding(Scope);
        internal sealed record ByKey(string Scope, Type KeyType, object? Key) : Binding(Scope);
    }
    internal enum Status { Present, Missing, NullAncestor }
    internal sealed record Result(Status Status, InspectionPath Path, InspectionNode? Node);
    internal sealed record Step(string? Member, string? Scope, CatalogKind Kind, Type? KeyType, bool MapKey = false);
    internal sealed record Definition(string Id, Type Type, ImmutableArray<Step> Steps);

    private readonly Dictionary<string, Definition> fields = new(StringComparer.Ordinal);
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal CatalogSelectionProbe(CatalogShape root) => Visit(root, "", [], new HashSet<Type>());
    internal IReadOnlyCollection<Definition> Fields => fields.Values;

    private static string Encode(string member)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        var result = new StringBuilder();
        foreach (byte b in Utf8.GetBytes(member))
        {
            if (b is >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z' or
                >= (byte)'0' and <= (byte)'9' or (byte)'.' or (byte)'_' or (byte)'~' or (byte)'-')
                result.Append((char)b);
            else result.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        }
        return result.ToString();
    }
    private static string Append(string path, string segment) => path.Length == 0 ? segment : path + "/" + segment;
    private void Visit(CatalogShape shape, string path, ImmutableArray<Step> steps, HashSet<Type> active)
    {
        if (shape.Kind == CatalogKind.Scalar)
        {
            Add("auto:" + path, shape.Type, steps);
            return;
        }
        if (!active.Add(shape.Type)) throw new NotSupportedException("Recursive catalog path: " + path);
        try
        {
            if (shape.Kind == CatalogKind.Object)
            {
                foreach (var member in shape.Members!)
                    Visit(member.Shape(), Append(path, "m:" + Encode(member.Id)),
                        steps.Add(new(member.Id, null, CatalogKind.Object, null)), active);
            }
            else if (shape.Kind is CatalogKind.Sequence or CatalogKind.KeyedSequence or CatalogKind.Map or CatalogKind.Set)
            {
                string scope = "auto:" + path;
                if (shape.Kind == CatalogKind.Map)
                    Add("auto:" + Append(path, "k"), shape.KeyType!,
                        steps.Add(new(null, scope, shape.Kind, shape.KeyType, true)));
                Visit(shape.Element!(), Append(path, "e"),
                    steps.Add(new(null, scope, shape.Kind, shape.KeyType)), active);
            }
            else throw new NotSupportedException("Unsupported catalog shape: " + path);
        }
        finally { active.Remove(shape.Type); }
    }
    private void Add(string id, Type type, ImmutableArray<Step> steps)
    {
        if (!fields.TryAdd(id, new(id, type, steps))) throw new ArgumentException("Duplicate field: " + id);
    }
    internal PreparedSelection Prepare(string field, params Binding[] bindings)
    {
        if (!fields.TryGetValue(field, out var definition)) throw new ArgumentException("Unknown field: " + field);
        var scopes = definition.Steps.Where(s => s.Scope is not null).ToArray();
        if (scopes.Length != bindings.Length) throw new ArgumentException("Incorrect binding count.");
        for (int i = 0; i < scopes.Length; i++)
        {
            var step = scopes[i];
            var binding = bindings[i];
            if (binding.Scope != step.Scope) throw new ArgumentException("Incorrect binding scope.");
            switch (binding)
            {
                case Binding.All: break;
                case Binding.ByIndex index when step.Kind == CatalogKind.Sequence && index.Index >= 0: break;
                case Binding.ByKey key when step.Kind != CatalogKind.Sequence && key.KeyType == step.KeyType &&
                    (key.Key is null
                        ? step.Kind == CatalogKind.Set && (!key.KeyType.IsValueType || Nullable.GetUnderlyingType(key.KeyType) is not null)
                        : key.KeyType.IsInstanceOfType(key.Key)): break;
                default: throw new ArgumentException("Invalid binding.");
            }
        }
        return new(definition, bindings.ToImmutableArray());
    }

    internal sealed class PreparedSelection(Definition definition, ImmutableArray<Binding> bindings)
    {
        internal IEnumerable<Result> Read(InspectionNode root) => Visit(root, InspectionPath.Root, 0, 0);

        // This is a separate logical comparison, not filtering domain Changes.
        // The normal comparison/projection engine operates on a restricted
        // tree whose scalar nodes are the existing inspection cache entries.
        internal SnapshotComparison.DeferredComparisonProbe CompareSelected(InspectionNode before, InspectionNode after)
        {
            if (bindings.Any(b => b is Binding.ByIndex))
                throw new NotSupportedException("Sparse positional logical comparison requires an explicit origin contract.");
            return SnapshotComparison.CompareDeferredForProbe(
                Restrict(before, 0, 0), Restrict(after, 0, 0));
        }

        private InspectionNode Restrict(InspectionNode node, int stepIndex, int bindingIndex)
        {
            if (stepIndex == definition.Steps.Length) return node;
            if (node is not InspectionNode.Group group)
            {
                if (node is InspectionNode.Scalar { Value: null }) return node;
                throw new InvalidOperationException("Catalog shape mismatch.");
            }

            var step = definition.Steps[stepIndex];
            if (step.Member is { } member)
            {
                if (group.Kind != GroupKind.Object) throw new InvalidOperationException("Expected object.");
                for (int i = 0; i < group.Children.Count; i++)
                {
                    if (group.MemberIdentityForProbe(i).Id != member) continue;
                    int index = i;
                    return group.SelectObjectMemberForProbe(index,
                        () => Restrict(group.Children[index], stepIndex + 1, bindingIndex));
                }
                throw new InvalidOperationException("Catalog member missing from bound inspection.");
            }

            ValidateCollection(group, step);
            var binding = bindings[bindingIndex];
            int? selected = binding is Binding.ByKey key ? group.FindKeyForProbe(key.Key) : null;
            return group.SelectElementsForProbe(selected, index =>
            {
                if (step.MapKey)
                {
                    var identity = group.KeyIdentityForProbe(index);
                    return new InspectionNode.Scalar(identity, identity.Value, identity.Policy,
                        identity.Formatter, identity.StandardFormatter);
                }
                return Restrict(group.Children[index], stepIndex + 1, bindingIndex + 1);
            });
        }

        private static void ValidateCollection(InspectionNode.Group group, Step step)
        {
            bool compatible = step.Kind switch
            {
                CatalogKind.Sequence => group.Kind == GroupKind.Sequence,
                CatalogKind.KeyedSequence => group.Kind == GroupKind.KeyedSequence,
                CatalogKind.Map => group.Kind is GroupKind.Map or GroupKind.KeyedSequence,
                CatalogKind.Set => group.Kind == GroupKind.Set,
                _ => false
            };
            if (!compatible || group.KeyType != step.KeyType) throw new InvalidOperationException("Collection contract mismatch.");
        }
        private IEnumerable<Result> Visit(InspectionNode node, InspectionPath path, int stepIndex, int bindingIndex)
        {
            if (stepIndex == definition.Steps.Length)
            {
                yield return new(Status.Present, path, node);
                yield break;
            }
            if (node is not InspectionNode.Group group)
            {
                if (node is not InspectionNode.Scalar { Value: null }) throw new InvalidOperationException("Catalog shape mismatch.");
                yield return new(Status.NullAncestor, path, null);
                yield break;
            }
            var step = definition.Steps[stepIndex];
            if (step.Member is { } member)
            {
                if (group.Kind != GroupKind.Object) throw new InvalidOperationException("Expected object.");
                for (int i = 0; i < group.Children.Count; i++)
                {
                    var segment = group.MemberIdentityForProbe(i);
                    if (segment.Id != member) continue;
                    foreach (var result in Visit(group.Children[i], path.Append(segment), stepIndex + 1, bindingIndex))
                        yield return result;
                    yield break;
                }
                throw new InvalidOperationException("Catalog member missing from bound inspection.");
            }
            ValidateCollection(group, step);
            var binding = bindings[bindingIndex];
            // ByIndex can address the selected child directly.
            int start = binding switch
            {
                Binding.ByIndex index => index.Index,
                Binding.ByKey key => group.FindKeyForProbe(key.Key),
                _ => 0
            };
            if (start < 0)
            {
                yield return new(Status.Missing, path, null);
                yield break;
            }
            bool found = false;
            for (int i = start; i < group.Children.Count; i++)
            {
                PathSegment identity = step.Kind == CatalogKind.Sequence ? new PathSegment.Index(i) : group.KeyIdentityForProbe(i);
                 found = true;
                var childPath = path.Append(identity);
                if (step.MapKey)
                {
                    var key = (PathSegment.Key)identity;
                    yield return new(Status.Present, childPath, new InspectionNode.Scalar(key, key.Value, key.Policy,
                        key.Formatter, key.StandardFormatter));
                }
                else
                    foreach (var result in Visit(group.Children[i], childPath, stepIndex + 1, bindingIndex + 1))
                        yield return result;
                if (binding is not Binding.All) yield break;
            }
            if (!found && binding is not Binding.All) yield return new(Status.Missing, path, null);
        }
    }
}
