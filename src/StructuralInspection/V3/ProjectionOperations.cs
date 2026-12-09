namespace StructuralInspection;

/// <summary>元スナップショットと比較結果を再利用する投影操作。</summary>
public static class ProjectionOperations
{
    public static ProjectedNode? Project(this InspectionNode snapshot,ProjectionOptions? options=null)
        =>ProjectionEngine.Project(snapshot,(options??ProjectionOptions.Empty).Rules.Resolve);

    public static ProjectedComparison Project(this Comparison comparison,ProjectionOptions? options=null,
        bool changesOnly=true)
        =>comparison.Project(options,options,changesOnly);

    public static ProjectedComparison Project(this Comparison comparison,ProjectionOptions? beforeOptions,
        ProjectionOptions? afterOptions,bool changesOnly=true)
        =>ProjectionEngine.Project(comparison,changesOnly,
            (beforeOptions??ProjectionOptions.Empty).Rules.Resolve,
            (afterOptions??ProjectionOptions.Empty).Rules.Resolve);
}
