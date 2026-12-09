namespace StructuralInspection;

// Candidate facade over the existing engine. Keep the result implementation
// internal until the public result contract is approved; do not wrap/copy trees.
internal static class ProjectionOperations
{
    internal static ProjectedNode? Project(this InspectionNode snapshot,ProjectionOptions? options=null)
        =>ProjectionEngine.Project(snapshot,(options??ProjectionOptions.Empty).Rules.Resolve);

    internal static ProjectedComparison Project(this Comparison comparison,ProjectionOptions? options=null,
        bool changesOnly=true)
        =>comparison.Project(options,options,changesOnly);

    internal static ProjectedComparison Project(this Comparison comparison,ProjectionOptions? beforeOptions,
        ProjectionOptions? afterOptions,bool changesOnly=true)
        =>ProjectionEngine.Project(comparison,changesOnly,
            (beforeOptions??ProjectionOptions.Empty).Rules.Resolve,
            (afterOptions??ProjectionOptions.Empty).Rules.Resolve);
}
