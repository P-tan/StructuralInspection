using System.Reflection;
using StructuralInspection;
using StructuralInspection.Generated;

// Test adapter, not a public entry point. Both paths keep the original evaluator.
internal static class FiniteCatalog
{
    internal static FieldCatalog<T> Create<T, TRecursive>(string id, int levels, bool reflection)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(levels, 1);
        if (reflection)
        {
            var plan = new ReflectionPlanBuilder(InspectionConfiguration.Empty).Build(typeof(T));
            return Build(plan.DescribeCatalog(), input => plan.InspectNode(input, TraversalState.Root, PathSegment.Root.Instance));
        }

        // Locate the compiler's numbered descriptor without depending on its name.
        // The generated inspection plan itself uses the ordinary typed binder.
        var field = typeof(GeneratedInspectionExtensions.ConfiguredSchemas)
            .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(GeneratedSchema<T>));
        var schema = (GeneratedSchema<T>)field.GetValue(null)!;
        var generated = schema.Bind(new GeneratedPlanContext(InspectionConfiguration.Empty), default);
        return Build(generated.DescribeCatalog(), input => generated.InspectNode(input, TraversalState.Root, PathSegment.Root.Instance));

        FieldCatalog<T> Build(CatalogShape shape, Func<T, InspectionNode> inspect)
        {
            var bounded = Limit(shape, typeof(TRecursive), levels);
            return new(new(id), metadata => new(bounded, inspect, metadata, finiteDefinition: true));
        }
    }

    // Every expansion along a recursive edge consumes one occurrence of target.
    // Other branches keep their original shape. Cache the transformed resolver
    // (not just its result), since SharedCatalogGraph uses it as node identity.
    private static CatalogShape Limit(CatalogShape root, Type target, int levels)
    {
        var cache = new Dictionary<(Func<CatalogShape>, int), Func<CatalogShape>?>();
        var active = new HashSet<(Func<CatalogShape>, int)>();
        var heights = new Dictionary<Func<CatalogShape>, int>();
        var graph = Resolve(() => root, levels, 0);
        return graph!();

        Func<CatalogShape>? Resolve(Func<CatalogShape> source, int remaining, int depth)
        {
            var key = (source, remaining);
            if (cache.TryGetValue(key, out var known))
            {
                if (known is not null) CheckDepth(depth + heights[known]);
                return known;
            }
            if (!active.Add(key)) throw new NotSupportedException("Unbounded recursive branch.");
            var shape = source();
            if (shape.Kind == CatalogKind.Object && shape.Type == target)
            {
                if (remaining == 0) return Complete(null);
                remaining--;
            }
            int height = shape.Kind == CatalogKind.Scalar ? 0 : 1;
            CheckDepth(depth + height);
            if (shape.Kind == CatalogKind.Object)
            {
                var members = new List<CatalogMember>();
                foreach (var member in shape.Members!)
                {
                    var child = Resolve(member.Shape, remaining, depth + 1);
                    if (child is null) continue;
                    height = Math.Max(height, 1 + heights[child]);
                    members.Add(member with { Shape = child });
                }
                shape = shape with { Members = members };
            }
            else if (shape.Element is not null)
            {
                var child = Resolve(shape.Element, remaining, depth + 1);
                if (child is null) return Complete(null);
                height += heights[child];
                shape = shape with { Element = child };
            }
            Func<CatalogShape> result = () => shape;
            heights.Add(result, height);
            return Complete(result);

            Func<CatalogShape>? Complete(Func<CatalogShape>? value)
            {
                active.Remove(key);
                cache.Add(key, value);
                return value;
            }
        }

        static void CheckDepth(int depth)
        {
            if (depth > 256) throw new NotSupportedException("Selection exceeds inspection depth.");
        }
    }
}
