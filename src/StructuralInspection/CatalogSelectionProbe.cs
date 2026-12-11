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

        internal SnapshotComparison.DeferredComparisonProbe CompareSelected(InspectionNode before, InspectionNode after)
            => CompareSelected(before, after, [this]);

        // A selected comparison owns a separate logical structure. Both
        // sides reuse the same original memoized scalar nodes and identity.
        // All selected fields are grouped by prefix rather than evaluated
        // in separate comparisons or traversed as independent trees.
        internal static SnapshotComparison.DeferredComparisonProbe CompareSelected(
            InspectionNode before, InspectionNode after, IReadOnlyList<PreparedSelection> selections)
        {
            if (selections.Count == 0) throw new ArgumentException("No selected fields.");
            var cursors = selections.Select(s => s.InitialCursor()).ToArray();
            // Reject overlapping selection of the same field when an All
            // binding or exactly equal binding already covers that scope.
            for (int i = 0; i < cursors.Length; i++)
                for (int j = 0; j < i; j++)
                    if (cursors[i].Definition.Id == cursors[j].Definition.Id &&
                        cursors[i].Bindings.Length == cursors[j].Bindings.Length &&
                        cursors[i].Bindings.Zip(cursors[j].Bindings).All(p =>
                            p.First is Binding.All || p.Second is Binding.All || p.First.Equals(p.Second)))
                        throw new ArgumentException("Overlapping field selection.");
            return SnapshotComparison.CompareDeferredForProbe(
                Restrict(before, cursors), Restrict(after, cursors));
        }

        private Cursor InitialCursor() => new(definition, bindings, 0, 0);
        private sealed record Cursor(Definition Definition, ImmutableArray<Binding> Bindings, int StepIndex, int BindingIndex)
        {
            internal bool Complete => StepIndex == Definition.Steps.Length;
            internal Step Step => Definition.Steps[StepIndex];
            internal Binding Binding => Bindings[BindingIndex];
            internal Cursor Next(bool repeated) => this with
            {
                StepIndex = StepIndex + 1,
                BindingIndex = BindingIndex + (repeated ? 1 : 0)
            };
        }

        private static InspectionNode Restrict(InspectionNode node, Cursor[] cursors)
        {
            if (cursors.Any(c => c.Complete))
            {
                // Two distinct key selectors may resolve to one element
                // under the actual comparer. Detect this at the leaf.
                if (cursors.Length != 1 || !cursors[0].Complete)
                    throw new ArgumentException("Duplicate or conflicting runtime selection.");
                return node;
            }

            if (node is not InspectionNode.Group group)
            {
                if (node is InspectionNode.Scalar { Value: null }) return node;
                throw new InvalidOperationException("Catalog shape mismatch.");
            }

            if (group.Kind == GroupKind.Object)
            {
                var byMember = cursors.GroupBy(c => c.Step.Member ??
                    throw new InvalidOperationException("Expected member."), StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Select(c => c.Next(false)).ToArray(), StringComparer.Ordinal);
                var byIndex = new Dictionary<int, Cursor[]>();
                for (int i = 0; i < group.Children.Count; i++)
                    if (byMember.TryGetValue(group.MemberIdentityForProbe(i).Id, out var members))
                        byIndex.Add(i, members);
                if (byIndex.Count != byMember.Count)
                    throw new InvalidOperationException("Catalog member missing from bound inspection.");
                return group.SelectObjectMembersForProbe(byIndex.Keys.Order().ToArray(),
                    i => Restrict(group.Children[i], byIndex[i]));
            }

            foreach (var cursor in cursors) ValidateCollection(group, cursor.Step);
            var all = cursors.Where(c => c.Binding is Binding.All).ToArray();
            var specific = new Dictionary<int, List<Cursor>>();
            foreach (var cursor in cursors)
            {
                int index = cursor.Binding switch
                {
                    Binding.ByKey key => group.FindKeyForProbe(key.Key),
                    Binding.ByIndex position => position.Index < group.Children.Count ? position.Index : -1,
                    _ => -1
                };
                if (index < 0) continue;
                if (!specific.TryGetValue(index, out var selected)) specific.Add(index, selected = []);
                selected.Add(cursor);
            }
            int[]? indices = all.Length != 0 ? null : specific.Keys.Order().ToArray();
            return group.SelectElementsForProbe(indices, index =>
            {
                var selected = specific.TryGetValue(index, out var additional)
                    ? all.Concat(additional).ToArray() : all;
                if (selected[0].Step.Kind == CatalogKind.Map)
                    return RestrictMapEntry(group,index,selected);
                return Restrict(group.Children[index], selected.Select(c => c.Next(true)).ToArray());
            });
        }

        // Stable, distinct logical paths for key and value. The actual
        // map key remains the entry identity. A scalar value at the entry
        // root gets a shallow node copy only to change its segment; nested
        // values and all getter/format/equality state remain shared.
        private static readonly PathSegment.Member MapKey = new("k","Key");
        private static readonly PathSegment.Member MapValue = new("e","Value");

        private static InspectionNode RestrictMapEntry(InspectionNode.Group group,int index,Cursor[] selected)
        {
            var keys = selected.Where(c=>c.Step.MapKey).ToArray();
            if (keys.Length > 1) throw new ArgumentException("Duplicate map key selection.");
            var values = selected.Where(c=>!c.Step.MapKey).Select(c=>c.Next(true)).ToArray();
            var members = ImmutableArray.CreateBuilder<PathSegment.Member>(2);
            if (keys.Length != 0) members.Add(MapKey);
            if (values.Length != 0) members.Add(MapValue);
            var names = members.ToImmutable();
            var identity = group.KeyIdentityForProbe(index);
            return InspectionNode.Group.DeferredObjectForProbe(identity,names,i =>
                ReferenceEquals(names[i],MapKey)
                    ? new InspectionNode.Scalar(MapKey,identity.Value,identity.Policy,identity.Formatter,identity.StandardFormatter)
                    : Restrict(group.Children[index],values).WithLogicalSegmentForProbe(MapValue),
                group.DeclaredType!);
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
