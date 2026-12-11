namespace StructuralInspection;

// The result/comparison model depends only on this internal value-plane
// contract, never on the generated or reflection execution plans.
internal interface ITypedRows
{
    ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,Func<int,(int Before,int After)>? match=null);
}

// Spike: typed access to the actual original source slot, not reconstructed values.
internal interface IElementSlots<T>
{
    T GetElement(int slot);
}

internal interface ITypedRowComparison
{
    bool IsScalarElement => false;
    int MemberCount { get; }
    bool SupportsRow(int index);
    int MemberIndex(int orderedMember);
    Change? GetChange(int index,int orderedMember);
}


// Optional bulk traversal of matched positional scalar elements.
internal interface IScalarRangeComparison
{
    int MatchedCount { get; }
    IEnumerable<Change> EnumerateMatchedChanges();
}
