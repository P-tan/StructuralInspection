namespace StructuralInspection;

// The result/comparison model depends only on this internal value-plane
// contract, never on the generated or reflection execution plans.
internal interface ITypedRows
{
    // Only complete scalar members of the same rows may share the typed slots.
    ITypedRows? SelectMembers(string[] ids) => null;
    // A null result for an individual row requests normal traversal (null, cycle or depth limit).
    Func<int,bool?>? BindPredicate(string member, Func<object?,bool> test) => null;
    ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,Func<int,(int Before,int After)>? match=null);
}

// Typed access to the actual original source slot, not reconstructed values.
internal interface IElementSlots<T>
{
    T GetElement(int slot);
}

internal sealed class ElementSlots<T>(Func<int,T> read):IElementSlots<T>
{
    public T GetElement(int slot)=>read(slot);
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
