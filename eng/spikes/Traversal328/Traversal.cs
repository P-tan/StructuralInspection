using StructuralInspection;

// 呼び出しやすさを検証する利用者側の試作。
internal static class Traversal
{
    internal static IEnumerable<FieldDefinition> GetAncestors<T>(this FieldCatalog<T> catalog, FieldReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (!catalog.TryGetField(reference, out var field))
            throw new ArgumentException("Unknown field.", nameof(reference));
        return Parents(field);

        IEnumerable<FieldDefinition> Parents(FieldDefinition current)
        {
            while (current.Parent is { } parent)
            {
                if (!catalog.TryGetField(parent, out var next))
                    throw new InvalidOperationException("Broken parent chain.");
                yield return next;
                current = next;
            }
        }
    }

    internal static IEnumerable<FieldDefinition> GetDescendants<T>(this FieldCatalog<T> catalog,
        FieldReference? parent = null, int? maxDepth = null)
    {
        if (maxDepth < 0) throw new ArgumentOutOfRangeException(nameof(maxDepth));
        var start = catalog.GetChildren(parent);
        if (maxDepth is null && catalog.IsRecursive)
            throw new InvalidOperationException("Specify maxDepth.");
        return maxDepth == 0 ? [] : Visit(start, maxDepth ?? int.MaxValue);

        IEnumerable<FieldDefinition> Visit(IEnumerable<FieldDefinition> children, int limit)
        {
            var stack = new Stack<IEnumerator<FieldDefinition>>();
            stack.Push(children.GetEnumerator());
            try
            {
                while (stack.TryPeek(out var siblings))
                {
                    if (!siblings.MoveNext())
                    {
                        stack.Pop().Dispose();
                        continue;
                    }
                    var current = siblings.Current;
                    yield return current;
                    if (stack.Count < limit && current.Kind != FieldKind.Scalar)
                        stack.Push(catalog.GetChildren(current.Reference).GetEnumerator());
                }
            }
            finally
            {
                while (stack.TryPop(out var remaining)) remaining.Dispose();
            }
        }
    }
}
