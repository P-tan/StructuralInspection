namespace StructuralInspection;

// Scalar sequences share the same comparison slot contract as flat rows,
// with one event per matched position and no member alignment.
internal sealed class TypedScalarSequence<T> : ITypedRows
{
    private readonly ScalarBinding<T> plan;
    private readonly IEqualityComparer<T> comparer;
    private readonly DeferredInspectionList<T>? values;
    private readonly T[]? trustedArray;
    private readonly bool bulkDefault;
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal TypedScalarSequence(IReadOnlyList<T> source,ScalarBinding<T> plan,
        IEqualityComparer<T> collectionComparer,IInspectionEquality? policy)
    {
        this.plan=plan;
        comparer=plan.UsesNativeScalarEquality ? collectionComparer : plan.Comparer;
        // A real array has no user-defined indexer; inputs remain immutable.
        trustedArray=source as T[];
        if(trustedArray is null)values=new(source.Count,i=>source[i]);
        bulkDefault=plan.UsesNativeScalarEquality && ReferenceEquals(comparer,EqualityComparer<T>.Default)
            && trustedArray is not null && IsPureDefaultType();
        nodes=new(source.Count,i=>plan.CreateNode(Read(i),new PathSegment.Index(i),policy));
    }

    private T Read(int index)=>trustedArray is {} array?array[index]:values![index];

    private static bool IsPureDefaultType()
        => typeof(T)==typeof(int)||typeof(T)==typeof(uint)||typeof(T)==typeof(long)||
           typeof(T)==typeof(ulong)||typeof(T)==typeof(short)||typeof(T)==typeof(ushort)||
           typeof(T)==typeof(byte)||typeof(T)==typeof(sbyte)||typeof(T)==typeof(char)||
           typeof(T)==typeof(bool)||typeof(T)==typeof(float)||typeof(T)==typeof(double);

    internal InspectionNode Node(int index)=>nodes[index];

    public ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,
        Func<int,(int Before,int After)>? match=null)
        => match is null && other is TypedScalarSequence<T> typed && ReferenceEquals(plan,typed.plan)
            ? new ScalarComparison(this,typed,path,count) : null;

    private sealed class ScalarComparison : ITypedRowComparison,IScalarRangeComparison
    {
        private const int BlockSize=256;
        private readonly DeferredInspectionList<Change?> changes;
        private readonly DeferredInspectionList<bool>? equalBlocks;
        public int MatchedCount=>changes.Count;
        internal ScalarComparison(TypedScalarSequence<T> before,TypedScalarSequence<T> after,
            InspectionPath path,int count)
        {
            if(before.bulkDefault && after.bulkDefault)
                equalBlocks=new(count/BlockSize+(count%BlockSize==0?0:1),block=>
                {
                    int start=block*BlockSize;
                    int length=Math.Min(BlockSize,count-start);
                    // Default equality, not byte equality: NaN and signed zero.
                    return MemoryExtensions.SequenceEqual<T>(
                        before.trustedArray!.AsSpan(start,length),after.trustedArray!.AsSpan(start,length),
                        EqualityComparer<T>.Default);
                });
            changes=new(count,i=>
            {
                var same=ScalarBinding<T>.PolicyEquals(before.Read(i),after.Read(i),before.comparer);
                return same ? null : new Change.Modified(path.Append(new PathSegment.Index(i)),before.Node(i),after.Node(i));
            });
        }
        public bool IsScalarElement=>true;
        public int MemberCount=>1;
        public bool SupportsRow(int index)=>index<changes.Count;
        public int MemberIndex(int orderedMember)=>throw new InvalidOperationException("Scalar elements have no member slot.");
        public Change? GetChange(int index,int orderedMember)
            => equalBlocks is not null && equalBlocks[index/BlockSize]?null:changes[index];

        public IEnumerable<Change> EnumerateMatchedChanges()
        {
            if(equalBlocks is null)
            {
                for(int i=0;i<changes.Count;i++)
                    if(changes[i] is {} change)yield return change;
                yield break;
            }
            for(int block=0;block<equalBlocks.Count;block++)
            {
                if(equalBlocks[block])continue;
                int start=block*BlockSize;
                int end=start+Math.Min(BlockSize,changes.Count-start);
                for(int i=start;i<end;i++)
                    if(changes[i] is {} change)yield return change;
            }
        }
    }
}
