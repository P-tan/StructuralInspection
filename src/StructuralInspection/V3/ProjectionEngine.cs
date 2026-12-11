using System.Collections.Immutable;

namespace StructuralInspection;

// Internal normalized rules. Rule binding (attributes and typed/path options)
// is separate from the tree transformation. No comparison or presentation
// callback is invoked by this engine.
internal readonly record struct ProjectionRule(bool Ignore = false, int? Order = null,
    bool Flatten = false, bool ComposeName = false, string Separator = ".",
    ProjectionShape Shape = ProjectionShape.Original, DisplayKeyRule? DisplayKey = null);

/// <summary>コレクションの表示キーの取得元。</summary>
public enum DisplayKeyKind
{
    /// <summary>元の比較用Identity。</summary>
    Identity,
    /// <summary>元の位置。</summary>
    SourceIndex,
    /// <summary>投影後の位置。</summary>
    ProjectedIndex,
    /// <summary>元の直接Scalarメンバー。</summary>
    Member
}
internal sealed record DisplayKeyRule(DisplayKeyKind Kind, string? MemberId = null);

/// <summary>元構造に対する投影形状。</summary>
public enum ProjectionShape
{
    /// <summary>元の構造形状。</summary>
    Original,
    /// <summary>キー付きシーケンスの連番表示。</summary>
    AsList,
    /// <summary>辞書のエントリ表示。</summary>
    AsEntries
}
/// <summary>元ノードまたは投影による合成行の役割。</summary>
public enum ProjectionRole
{
    /// <summary>元のノードを表す行。</summary>
    Node,
    /// <summary>合成辞書エントリ行。</summary>
    MapEntry,
    /// <summary>合成辞書キー行。</summary>
    MapKey
}

/// <summary>元の差分が投影結果に表れる範囲。</summary>
public enum ProjectionVisibility
{
    /// <summary>元差分が表示されない。</summary>
    Hidden,
    /// <summary>元差分の一部が表示される。</summary>
    PartiallyVisible,
    /// <summary>元差分が表示される。</summary>
    Visible
}
internal enum ProjectionSide { Before, After }

/// <summary>投影行の片側の元ノードとアドレス。投影後の位置とは独立します。</summary>
public sealed class ProjectionOrigin
{
    internal ProjectionOrigin(InspectionNode node,InspectionPath path,int? index)
    { Node=node; Path=path; Index=index; }
    /// <summary>片側の元ノード。</summary>
    public InspectionNode Node { get; }
    /// <summary>片側の実際の元パス。</summary>
    public InspectionPath Path { get; }
    /// <summary>位置情報。存在しなければnull。</summary>
    public int? Index { get; }
}

internal readonly record struct ProjectionNamePart(PathSegment Segment, string Separator, ProjectionOrigin Origin);

/// <summary>元の比較意味論を変更しない、読み取り専用の投影結果ノード。</summary>
/// <remarks>子の評価・格納方式は契約に含めません。同じ投影内の対応はSourceで確認します。</remarks>
[System.Diagnostics.DebuggerDisplay("{DebuggerText,nq}")]
public sealed class ProjectedNode
{
    private string DebuggerText => InspectionDebugView.Projected(this);
    internal ProjectedNode(ProjectionSource Source,ProjectionOrigin Origin,
        ImmutableArray<ProjectionNamePart> Name,ImmutableArray<ProjectedNode> Children,int? Index,
        ProjectionRole Role=ProjectionRole.Node,ProjectionShape Shape=ProjectionShape.Original,
        DisplayKeyRule? DisplayKey=null, Lazy<ImmutableArray<ProjectedNode>>? deferredChildren=null)
    {
        this.Source=Source;
        this.Origin=Origin;
        this.Name=Name;
        childArray=Children;
        this.deferredChildren=deferredChildren;
        this.Index=Index;
        this.Role=Role;
        this.Shape=Shape;
        this.DisplayKey=DisplayKey;
    }
    /// <summary>対応する左右の元情報。同じ投影内で対応する行は共有します。</summary>
    public ProjectionSource Source { get; }
    /// <summary>この行の片側の元情報。</summary>
    public ProjectionOrigin Origin { get; }
    internal ImmutableArray<ProjectionNamePart> Name { get; }
    private readonly ImmutableArray<ProjectedNode> childArray;
    private readonly Lazy<ImmutableArray<ProjectedNode>>? deferredChildren;
    internal ImmutableArray<ProjectedNode> ChildArray => deferredChildren?.Value ?? childArray;
    internal int? EvaluatedChildCountForProbe => deferredChildren is { IsValueCreated:false }
        ? null : ChildArray.Length;
    /// <summary>投影された直下の子。格納形式や参照同一性を保証しません。</summary>
    public IEnumerable<ProjectedNode> Children => ChildArray;
    /// <summary>位置情報。存在しなければnull。</summary>
    public int? Index { get; }
    /// <summary>元ノードまたは合成行の役割。</summary>
    public ProjectionRole Role { get; }
    /// <summary>出力構造の投影形状。</summary>
    public ProjectionShape Shape { get; }
    internal DisplayKeyRule? DisplayKey { get; }

    internal ProjectedNode WithPosition(int position,DisplayKeyRule? key)
        =>new(Source,Origin,Name,childArray,position,Role,Shape,key,deferredChildren);

    internal ProjectedNode WithName(ImmutableArray<ProjectionNamePart> name)
        =>new(Source,Origin,name,childArray,Index,Role,Shape,DisplayKey,deferredChildren);

    internal ProjectedNode AsEntryValue()
        =>new(Source,Origin,[],childArray,1,Role,Shape,DisplayKey,deferredChildren);

    /// <summary>この行が直接表す元の差分。合成行や祖先差分の子孫ではnullです。</summary>
    public Change? DirectChange => Role == ProjectionRole.Node ? Source.DirectChange : null;
    // Raw value convenience for internal tests and rendering.
    internal object? Value => Role switch
    {
        ProjectionRole.MapKey => ((PathSegment.Key)Origin.Node.Segment).Value,
        ProjectionRole.Node when Origin.Node is InspectionNode.Scalar scalar => scalar.Value,
        _ => null
    };
}

/// <summary>左右の投影ツリーと元の差分の可視性。</summary>
[System.Diagnostics.DebuggerDisplay("{DebuggerText,nq}")]
public sealed class ProjectedComparison
{
    private string DebuggerText => $"Changes = {Changes.Count}, Before = {(Before is null ? "hidden" : "present")}, After = {(After is null ? "hidden" : "present")}";
    internal ProjectedComparison(ProjectedNode? before,ProjectedNode? after,
        ImmutableArray<(Change Change,ProjectionVisibility Visibility)> changes)
    { Before=before; After=after; Changes=new(changes); }

    /// <summary>変更前の投影ルート。除外時はnull。</summary>
    public ProjectedNode? Before { get; }
    /// <summary>変更後の投影ルート。除外時はnull。</summary>
    public ProjectedNode? After { get; }
    /// <summary>元の全差分と各差分の可視性。非表示差分も保持します。</summary>
    public InspectionArray<(Change Change,ProjectionVisibility Visibility)> Changes { get; }
}

internal static class ProjectionEngine
{
    // The source is built once and reused on both sides, so no additional
    // key equality calls or comparison matching is required for projection.
    private sealed class SourceTree(ProjectionSource source,Func<ImmutableArray<SourceTree>> children,bool deferred)
    {
        private readonly Lazy<ImmutableArray<SourceTree>> storage=new(children);
        internal ProjectionSource Source { get; }=source;
        internal ImmutableArray<SourceTree> Children => storage.Value;
        internal SourceTree Initialize()
        {
            if(!deferred) _=Children;
            return this;
        }
    }

    private sealed class Coverage
    {
        internal bool Visible;
        internal bool Hidden;
        internal Dictionary<ProjectionSource,int>? BeforeRows;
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

    private static ProjectionRule Default(ProjectionOrigin origin) => ProjectionRules.Empty.Resolve(origin);


    // Internal spike: projection and exact coverage share the same
    // rendered rows, rule resolutions and source tree. Hidden branches
    // are registered without expanding their descendants.
    internal sealed class DeferredProjectionProbe(ProjectedNode? before,ProjectedNode? after,
        Func<InspectionArray<(Change Change,ProjectionVisibility Visibility)>> coverage)
    {
        private readonly Lazy<InspectionArray<(Change Change,ProjectionVisibility Visibility)>> exact=new(coverage);
        internal ProjectedNode? Before { get; }=before;
        internal ProjectedNode? After { get; }=after;
        internal InspectionArray<(Change Change,ProjectionVisibility Visibility)> Changes => exact.Value;
    }

    internal static DeferredProjectionProbe ProjectDeferredForProbe(Comparison comparison,bool changesOnly,
        Func<ProjectionOrigin,ProjectionRule>? beforeRules=null,
        Func<ProjectionOrigin,ProjectionRule>? afterRules=null)
        => ProjectDeferredCore(ProjectionSource.From(comparison),comparison.Changes,changesOnly,beforeRules,afterRules);

    internal static DeferredProjectionProbe ProjectDeferredForProbe(
        SnapshotComparison.DeferredComparisonProbe comparison,bool changesOnly,
        Func<ProjectionOrigin,ProjectionRule>? beforeRules=null,
        Func<ProjectionOrigin,ProjectionRule>? afterRules=null)
        => ProjectDeferredCore(ProjectionSource.From(comparison.ProjectionRoot),comparison.Changes,
            changesOnly,beforeRules,afterRules);

    private static DeferredProjectionProbe ProjectDeferredCore(ProjectionSource source,IEnumerable<Change> changes,
        bool changesOnly,Func<ProjectionOrigin,ProjectionRule>? beforeRules,
        Func<ProjectionOrigin,ProjectionRule>? afterRules)
    {
        var tree=Build(source,changesOnly,true);
        var b=beforeRules??Default;
        var a=afterRules??Default;
        var session=new DeferredCoverage(changes);
        var before=Render(tree,ProjectionSide.Before,b,null,true,deferred:true,session:session).SingleOrDefault();
        var after=Render(tree,ProjectionSide.After,a,null,true,deferred:true,session:session).SingleOrDefault();
        return new(before,after,()=>session.Complete(before,after));
    }

    private sealed class DeferredCoverage
    {
        private readonly IEnumerable<Change> changes;
        private readonly object gate=new();
        private readonly Dictionary<Change,Coverage> coverage=new(ReferenceEqualityComparer.Instance);
        private readonly List<(SourceTree Tree,ProjectionSide Side)> hidden=[];
        private readonly Dictionary<Change.Reordered,(ImmutableArray<ProjectedNode> Before,
            ImmutableArray<ProjectedNode> After)> orders=new(ReferenceEqualityComparer.Instance);

        internal DeferredCoverage(IEnumerable<Change> changes) => this.changes=changes;

        private Coverage GetCoverage(Change change)
        {
            if(!coverage.TryGetValue(change,out var state))
                coverage.Add(change,state=new());
            return state;
        }

        internal void MarkRow(ProjectionSource source,bool visible)
        {
            if(source.RelatedChange is null or Change.Reordered)return;
            lock(gate)
            {
                _=GetCoverage(source.RelatedChange!);
                Mark(source,coverage,visible);
            }
        }

        internal void HideBranch(SourceTree tree,ProjectionSide side)
        {
            lock(gate) hidden.Add((tree,side));
        }

        internal void Order(Change.Reordered change,ProjectionSide side,
            ImmutableArray<ProjectedNode>.Builder rows)
        {
            lock(gate)
            {
                orders.TryGetValue(change,out var pair);
                if(side==ProjectionSide.Before)pair.Before=rows.ToImmutable();
                else pair.After=rows.ToImmutable();
                orders[change]=pair;
            }
        }

        internal InspectionArray<(Change Change,ProjectionVisibility Visibility)> Complete(
            ProjectedNode? before,ProjectedNode? after)
        {
            // Never hold the coverage lock while forcing row evaluation.
            // Lazy child storage serializes its own evaluation; coverage
            // callbacks may run from another reader concurrently.
            Force(before);
            Force(after);
            var allChanges=changes.ToArray();
            lock(gate)
            {
                foreach(var branch in hidden) MarkHidden(branch.Tree,branch.Side);
                hidden.Clear();
                foreach(var entry in orders)
                {
                    var pair=entry.Value;
                    if(!pair.Before.IsDefault && !pair.After.IsDefault)
                    {
                        _=GetCoverage(entry.Key);
                        RecordOrder(coverage[entry.Key],ProjectionSide.Before,pair.Before.ToBuilder(),entry.Key);
                        RecordOrder(coverage[entry.Key],ProjectionSide.After,pair.After.ToBuilder(),entry.Key);
                    }
                }
                orders.Clear();
                return new(allChanges.Select(change=>
                {
                    var state=GetCoverage(change);
                    return (change,state.Visible
                        ? state.Hidden?ProjectionVisibility.PartiallyVisible:ProjectionVisibility.Visible
                        : ProjectionVisibility.Hidden);
                }).ToImmutableArray());
            }
        }

        private static void Force(ProjectedNode? row)
        {
            if(row is null)return;
            foreach(var child in row.ChildArray)Force(child);
        }

        private void MarkHidden(SourceTree tree,ProjectionSide side)
        {
            var source=tree.Source;
            if(Origin(source,side) is null)return;
            if(source.RelatedChange is {} change && change is not Change.Reordered)
                _=GetCoverage(change);
            Mark(source,coverage,false);
            // Every descendant of a side-only structural boundary belongs
            // to this event. There are no independent descendant events
            // to mark; hidden payloads need not be expanded.
            if(source.RelatedChange is not null &&
                (source.IsBoundary || source.DirectChange is Change.Added or Change.Removed ||
                 source.DirectChange is null))
                return;
            foreach(var child in tree.Children)MarkHidden(child,side);
        }
    }

    private static SourceTree Build(ProjectionSource source,bool changesOnly,bool deferred=false)
        => new SourceTree(source,()=>source.EnumerateChildren(changesOnly)
            .Select(child=>Build(child,changesOnly,deferred)).ToImmutableArray(),deferred).Initialize();

    private static ProjectionOrigin? Origin(ProjectionSource source,ProjectionSide side)
        => side==ProjectionSide.Before
            ? source.Before is {} b ? new(b,source.BeforePath!,source.BeforeIndex) : null
            : source.After is {} a ? new(a,source.AfterPath!,source.AfterIndex) : null;

    private static void Mark(ProjectionSource source,Dictionary<Change,Coverage>? coverage,bool visible)
    {
        if(coverage is null || source.RelatedChange is not {} change || change is Change.Reordered) return;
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

    // Consider only pairs visible on both sides. Reading projected positions
    // in after order detects inversions without calling any key comparer.
    private static void RecordOrder(Coverage coverage, ProjectionSide side,
        ImmutableArray<ProjectedNode>.Builder rows, Change.Reordered change)
    {
        if (side == ProjectionSide.Before)
        {
            coverage.BeforeRows = new(ReferenceEqualityComparer.Instance);
            foreach (var row in rows)
                if (row.Source.After is not null) coverage.BeforeRows.Add(row.Source, coverage.BeforeRows.Count);
            return;
        }
        if (coverage.BeforeRows is not { } before) return;
        int maximum = -1, count = 0;
        foreach (var row in rows)
        {
            if (!before.TryGetValue(row.Source, out int position)) continue;
            coverage.Visible |= position < maximum;
            maximum = Math.Max(maximum, position);
            count++;
        }
        coverage.Hidden = count != change.BeforeOrder.Length;
        coverage.BeforeRows = null;
    }

    private static readonly DisplayKeyRule ListKey = new(DisplayKeyKind.ProjectedIndex);

    private static ProjectedNode Entry(ProjectedNode value, int position)
    {
        var key = new ProjectedNode(value.Source, value.Origin, value.Name, [], 0, ProjectionRole.MapKey);
        return new(value.Source, value.Origin, [], [key, value.AsEntryValue()],
            position, ProjectionRole.MapEntry);
    }

    // A flattened row yields zero or more siblings. The root is never
    // flattened, and only Object children of an Object parent may be flattened.
    // Empty groups remain rows so emptiness and structural events are visible.
    private static ImmutableArray<ProjectedNode> Render(SourceTree tree,ProjectionSide side,
        Func<ProjectionOrigin,ProjectionRule> rules,Dictionary<Change,Coverage>? coverage,
        bool root,GroupKind? parentKind = null, ProjectionRule? resolved = null,bool deferred=false,
        DeferredCoverage? session=null)
    {
        var origin=Origin(tree.Source,side);
        if(origin is null) return [];
        var rule=resolved??rules(origin);
        if(rule.Ignore)
        {
            if(session is not null)session.HideBranch(tree,side);
            else if(!deferred || coverage is not null) Hide(tree,side,coverage);
            return [];
        }

        var group=origin.Node as InspectionNode.Group;
        bool isNull=origin.Node is InspectionNode.Scalar { Value: null };
        if(rule.Flatten)
        {
            if(root || parentKind!=GroupKind.Object || (!isNull && group?.Kind!=GroupKind.Object))
                throw new InvalidOperationException("Flatten requires an Object child or a null child of an Object parent.");
            if(isNull)
            {
                // No child can be promoted. This is a display omission, not
                // absence in the original snapshot or a new semantic delta.
                Mark(tree.Source,coverage,false);
                session?.MarkRow(tree.Source,false);
                return [];
            }
        }
        // Shape conversion changes children, not the existence of a row.
        // On a null side, retain the original scalar; no synthetic entry.
        if (!isNull && rule.Shape == ProjectionShape.AsEntries && group?.Kind != GroupKind.Map)
            throw new InvalidOperationException("AsEntries requires a map.");
        if (!isNull && rule.Shape == ProjectionShape.AsList && group?.Kind != GroupKind.KeyedSequence)
            throw new InvalidOperationException("AsList requires a keyed sequence.");
        Mark(tree.Source,coverage,true);
        session?.MarkRow(tree.Source,true);
        if (group is null)
            return [new(tree.Source,origin,root ? [] : [new(origin.Node.Segment,"",origin)],[],null)];
        var name=root ? ImmutableArray<ProjectionNamePart>.Empty :
            ImmutableArray.Create(new ProjectionNamePart(origin.Node.Segment,"",origin));
        // Flatten can affect the parent row list, so its immediate output must
        // be known now. Ordinary groups defer their complete child list.
        if(deferred && !rule.Flatten)
            return [new ProjectedNode(tree.Source,origin,name,[],null,Shape:rule.Shape,
                deferredChildren:new Lazy<ImmutableArray<ProjectedNode>>(()=>RenderChildren().ToImmutable()))];

        var output=RenderChildren();
        ImmutableArray<ProjectedNode>.Builder RenderChildren()
        {
            // Use the actual source-side order for unordered groups too. Alignment
            // enumerates object matches by comparison ID, not source display order.
            var children = new List<(SourceTree Tree, ProjectionRule Rule, int Position)>();
            Dictionary<InspectionNode,int>? order = null;
            if (group.Kind is not (GroupKind.Sequence or GroupKind.KeyedSequence))
            {
                order = new(ReferenceEqualityComparer.Instance);
                for (int i = 0; i < group.Children.Length; i++) order.Add(group.Children[i], i);
            }
            bool sorted = true;
            foreach (var child in tree.Children)
            {
                if (Origin(child.Source,side) is not { } item) continue;
                var childRule = rules(item);
                int position = item.Index ?? order![item.Node];
                sorted &= !childRule.Order.HasValue &&
                    (children.Count == 0 || children[^1].Position < position);
                children.Add((child,childRule,position));
            }
            if (!sorted)
                children.Sort(static (x,y) =>
                {
                    int priority = y.Rule.Order.HasValue.CompareTo(x.Rule.Order.HasValue);
                    if (priority != 0) return priority;
                    int byOrder = Nullable.Compare(x.Rule.Order,y.Rule.Order);
                    return byOrder != 0 ? byOrder : x.Position.CompareTo(y.Position);
                });
            var rowsOutput=ImmutableArray.CreateBuilder<ProjectedNode>();
            foreach(var child in children)
            {
                foreach(var row in Render(child.Tree,side,rules,coverage,false,group.Kind,child.Rule,deferred,session))
                    rowsOutput.Add(rule.Shape == ProjectionShape.AsEntries
                        ? Entry(row,rowsOutput.Count) : row.WithPosition(rowsOutput.Count,
                            rule.DisplayKey ?? (rule.Shape == ProjectionShape.AsList ? ListKey : row.DisplayKey)));
            }
            if (tree.Source.DirectChange is Change.Reordered reorder)
            {
                if(coverage is not null)RecordOrder(coverage[reorder],side,rowsOutput,reorder);
                session?.Order(reorder,side,rowsOutput);
            }

            return rowsOutput;
        }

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
                rows.Add(row.WithName(parts.MoveToImmutable()));
            }
            return rows.MoveToImmutable();
        }
        return [new ProjectedNode(tree.Source,origin,name,output.ToImmutable(),null,Shape:rule.Shape)];
    }
}
