using System.Collections.Immutable;

namespace StructuralInspection.V3;

// Internal normalized rules. Rule binding (attributes and typed/path options)
// is separate from the tree transformation. No comparison or presentation
// callback is invoked by this engine.
internal readonly record struct ProjectionRule(bool Ignore = false, int? Order = null,
    bool Flatten = false, bool ComposeName = false, string Separator = ".");

internal enum ProjectionVisibility { Hidden, PartiallyVisible, Visible }
internal enum ProjectionSide { Before, After }

internal sealed record ProjectionOrigin(InspectionNode Node, InspectionPath Path, int? Index);

internal readonly record struct ProjectionNamePart(PathSegment Segment, string Separator);

// Each side is transformed independently, retaining the same original source
// object for aligned rows. This permits asymmetrical options and boundaries
// without interpreting hidden/moved display rows as comparison changes.
internal sealed record ProjectedNode(ProjectionSource Source, ProjectionOrigin Origin,
    ImmutableArray<ProjectionNamePart> Name, ImmutableArray<ProjectedNode> Children, int? Index);

internal sealed class ProjectedComparison(ProjectedNode? before, ProjectedNode? after,
    ImmutableArray<(Change Change, ProjectionVisibility Visibility)> changes)
{
    internal ProjectedNode? Before { get; } = before;
    internal ProjectedNode? After { get; } = after;
    internal ImmutableArray<(Change Change, ProjectionVisibility Visibility)> Changes { get; } = changes;
}

internal static class ProjectionEngine
{
    // The source is built once and reused on both sides, so no additional
    // key equality calls or comparison matching is required for projection.
    private sealed record SourceTree(ProjectionSource Source, ImmutableArray<SourceTree> Children);

    private sealed class Coverage
    {
        internal bool Visible;
        internal bool Hidden;
    }

    internal static ProjectedNode? Project(InspectionNode snapshot,
        Func<ProjectionOrigin,ProjectionRule>? rules = null)
        => Render(Build(ProjectionSource.From(snapshot),false),ProjectionSide.After,
            rules ?? Default,null,true).SingleOrDefault();

    internal static ProjectedComparison Project(Comparison comparison,bool changesOnly,
        Func<ProjectionOrigin,ProjectionRule>? beforeRules = null,
        Func<ProjectionOrigin,ProjectionRule>? afterRules = null)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        var tree=Build(ProjectionSource.From(comparison),changesOnly);
        var coverage=new Dictionary<Change,Coverage>(ReferenceEqualityComparer.Instance);
        foreach(var change in comparison.Changes) coverage.Add(change,new());
        var before=Render(tree,ProjectionSide.Before,beforeRules??Default,coverage,true).SingleOrDefault();
        var after=Render(tree,ProjectionSide.After,afterRules??Default,coverage,true).SingleOrDefault();
        return new(before,after,comparison.Changes.Select(change=>
        {
            var state=coverage[change];
            return (change,state.Visible
                ? state.Hidden ? ProjectionVisibility.PartiallyVisible : ProjectionVisibility.Visible
                : ProjectionVisibility.Hidden);
        }).ToImmutableArray());
    }

    private static ProjectionRule Default(ProjectionOrigin origin) => new();

    private static SourceTree Build(ProjectionSource source,bool changesOnly)
        => new(source,source.EnumerateChildren(changesOnly).Select(child=>Build(child,changesOnly)).ToImmutableArray());

    private static ProjectionOrigin? Origin(ProjectionSource source,ProjectionSide side)
        => side==ProjectionSide.Before
            ? source.Before is {} b ? new(b,source.BeforePath!,source.BeforeIndex) : null
            : source.After is {} a ? new(a,source.AfterPath!,source.AfterIndex) : null;

    private static void Mark(ProjectionSource source,Dictionary<Change,Coverage>? coverage,bool visible)
    {
        if(coverage is null || source.RelatedChange is not {} change) return;
        var state=coverage[change];
        if(visible) state.Visible=true;
        else state.Hidden=true;
    }

    private static void Hide(SourceTree tree,ProjectionSide side,Dictionary<Change,Coverage>? coverage)
    {
        if(Origin(tree.Source,side) is null) return;
        Mark(tree.Source,coverage,false);
        foreach(var child in tree.Children) Hide(child,side,coverage);
    }

    // A flattened row yields zero or more siblings. The root is never
    // flattened, and only Object children of an Object parent may be flattened.
    // Empty groups remain rows so emptiness and structural events are visible.
    private static ImmutableArray<ProjectedNode> Render(SourceTree tree,ProjectionSide side,
        Func<ProjectionOrigin,ProjectionRule> rules,Dictionary<Change,Coverage>? coverage,
        bool root,GroupKind? parentKind = null, ProjectionRule? resolved = null)
    {
        var origin=Origin(tree.Source,side);
        if(origin is null) return [];
        var rule=resolved??rules(origin);
        if(rule.Ignore)
        {
            Hide(tree,side,coverage);
            return [];
        }

        var group=origin.Node as InspectionNode.Group;
        if(rule.Flatten && (root || parentKind!=GroupKind.Object || group?.Kind!=GroupKind.Object))
            throw new InvalidOperationException("Flatten requires an Object child of an Object parent.");
        Mark(tree.Source,coverage,true);
        // Use the actual source-side order for unordered groups too. Alignment
        // enumerates object matches by comparison ID, not source display order.
        var children=tree.Children.Select(child=>(Tree:child,Origin:Origin(child.Source,side)))
            .Where(x=>x.Origin is not null)
            .Select(x=>(x.Tree,Origin:x.Origin!,Rule:rules(x.Origin!))).ToArray();
        var sourceOrder=new Dictionary<InspectionNode,int>(ReferenceEqualityComparer.Instance);
        if(group is not null)
            for(int i=0;i<group.Children.Length;i++) sourceOrder.TryAdd(group.Children[i],i);
        var output=ImmutableArray.CreateBuilder<ProjectedNode>();
        foreach(var child in children.OrderBy(x=>x.Rule.Order.HasValue?0:1)
            .ThenBy(x=>x.Rule.Order).ThenBy(x=>sourceOrder[x.Origin.Node]))
        {
            foreach(var row in Render(child.Tree,side,rules,coverage,false,group?.Kind,child.Rule))
                output.Add(row with { Index=output.Count });
        }

        var name=root ? ImmutableArray<ProjectionNamePart>.Empty :
            ImmutableArray.Create(new ProjectionNamePart(origin.Node.Segment,""));
        if(rule.Flatten && output.Count!=0)
        {
            // Keep name parts as metadata; localized strings are composed
            // only in Presentation. Flatten blocks retain their order.
            if(!rule.ComposeName) return output.ToImmutable();
            var rows=ImmutableArray.CreateBuilder<ProjectedNode>(output.Count);
            foreach(var row in output)
            {
                var parts=ImmutableArray.CreateBuilder<ProjectionNamePart>(row.Name.Length+1);
                parts.AddRange(name);
                for(int i=0;i<row.Name.Length;i++)
                    parts.Add(i==0?row.Name[i] with { Separator=rule.Separator }:row.Name[i]);
                rows.Add(row with { Name=parts.MoveToImmutable() });
            }
            return rows.MoveToImmutable();
        }
        return [new ProjectedNode(tree.Source,origin,name,output.ToImmutable(),null)];
    }
}
