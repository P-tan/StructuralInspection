namespace StructuralInspection;

// Scalar sequences share the same comparison slot contract as flat rows,
// with one event per matched position and no member alignment.
internal sealed class TypedScalarSequence<T> : ITypedRows
{
    private readonly object plan;
    private readonly Func<T,T,bool?> equal;
    private readonly DeferredInspectionList<T> values;
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal TypedScalarSequence(IReadOnlyList<T> source,object plan,Func<T,T,bool?> equal,
        Func<T,int,InspectionNode> inspect)
    {
        this.plan=plan;
        this.equal=equal;
        values=new(source.Count,i=>source[i]);
        nodes=new(source.Count,i=>inspect(values[i],i));
    }

    internal InspectionNode Node(int index)=>nodes[index];

    public ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,
        Func<int,(int Before,int After)>? match=null)
        => match is null && other is TypedScalarSequence<T> typed && ReferenceEquals(plan,typed.plan)
            ? new ScalarComparison(this,typed,path,count) : null;

    private sealed class ScalarComparison : ITypedRowComparison
    {
        private readonly DeferredInspectionList<Change?> changes;
        internal ScalarComparison(TypedScalarSequence<T> before,TypedScalarSequence<T> after,
            InspectionPath path,int count)
        {
            changes=new(count,i=>
            {
                var same=before.equal(before.values[i],after.values[i])
                    ?? throw new InvalidOperationException("Inconsistent bound scalar plan.");
                return same ? null : new Change.Modified(path.Append(new PathSegment.Index(i)),before.Node(i),after.Node(i));
            });
        }
        public bool IsScalarElement=>true;
        public int MemberCount=>1;
        public bool SupportsRow(int index)=>index<changes.Count;
        public int MemberIndex(int orderedMember)=>throw new InvalidOperationException("Scalar elements have no member slot.");
        public Change? GetChange(int index,int orderedMember)=>changes[index];
    }
}
