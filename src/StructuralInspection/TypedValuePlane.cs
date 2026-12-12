using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;

namespace StructuralInspection;

internal sealed record TypedRowMember<TSource>(PathSegment.Member Name,
    Func<bool> IsScalar, Func<IReadOnlyList<TSource>, ITypedColumn> CreateColumn,
    Delegate? Getter = null);

internal sealed record TypedRowPlan<TSource>(
    Func<TSource, TraversalState, PathSegment, InspectionNode> InspectNode,
    TypedRowMember<TSource>[] Members, MemberLayout Layout);

// A typed single-side value cache owned by the inspection tree. The scalar
// node is a lazy view of the same slot, not a separate evaluation.
internal interface ITypedColumn
{
    bool? TryEqual(int index,ITypedColumn other,int otherIndex);
    object? Value(int index);
    InspectionNode Node(int index);
}

internal sealed class TypedColumn<TSource,TValue> : ITypedColumn
{
    private readonly ScalarBinding<TValue> plan;
    private IReadOnlyList<TValue> values;
    internal Func<TSource,TValue> Getter { get; }
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal TypedColumn(Func<TSource,TValue> getter,ScalarBinding<TValue> plan,
        PathSegment.Member member,IReadOnlyList<TSource> rows)
    {
        this.plan=plan;
        Getter=getter;
        values=new DeferredInspectionList<TValue>(rows.Count,i=>getter(rows[i]));
        nodes=new(rows.Count,i=>plan.CreateNode(values[i],member));
    }

    public bool? TryEqual(int index,ITypedColumn other,int otherIndex)
        => other is TypedColumn<TSource,TValue> typed && ReferenceEquals(plan,typed.plan)
            ? ScalarBinding<TValue>.PolicyEquals(values[index],typed.values[otherIndex],plan.Comparer) : null;
    public object? Value(int index)=>values[index];
    public InspectionNode Node(int index)=>nodes[index];

    // Only called during construction, before this column is published. The
    // validated index already stores the original value at every source slot.
    internal void UseValidatedKeys(IReadOnlyList<TValue> keys)=>values=keys;
}

// Flat scalar positional rows can avoid materializing groups, alignment
// nodes and boxed scalar values when testing equality.
internal sealed class TypedRows<T> : ITypedRows,IElementSlots<T>
{
    private readonly IReadOnlyList<T> rows;
    private readonly TypedRowPlan<T> plan;
    private readonly TraversalState ancestry;
    private readonly TypedRowMember<T>[] members;
    private readonly ITypedColumn[] columns;
    private IKeySlots? keys;
    private readonly bool checkReferences;

    private TypedRows(IReadOnlyList<T> rows,TypedRowPlan<T> plan,TraversalState ancestry)
    {
        this.rows=rows;
        this.plan=plan;
        this.ancestry=ancestry;
        checkReferences=!typeof(T).IsValueType && (typeof(T).IsInterface || ancestry.HasAncestor<T>());
        members=plan.Members;
        columns=members.Select(m=>m.CreateColumn(rows)).ToArray();
    }

    // Validity checks, keys, columns and projections can revisit one position.
    // A user indexer must share both its value and any failure across those reads.
    private static IReadOnlyList<T> CaptureRows(IEnumerable<T> source)
    {
        if (source is not IReadOnlyList<T> list) return source.ToArray();
        if (list is T[] or DeferredInspectionList<T> || list.GetType() == typeof(List<T>)) return list;
        return Memoize(list);

        static DeferredInspectionList<T> Memoize(IReadOnlyList<T> items)
            => new(items.Count, i => items[i]);
    }

    internal static InspectionNode.Group? TryCreate(TypedRowPlan<T>? plan,IReadOnlyCollection<T> values,
        TraversalState ancestry,PathSegment segment,Type declaredType)
    {
        if(plan is null || plan.Members.Length==0 || plan.Members.Any(m=>!m.IsScalar())) return null;
        var policies=BclCollectionPolicies.Instance;
        if(policies.SequenceKind(values)!=GroupKind.Sequence ||
            !ReferenceEquals(policies.SequencePolicy(values),EqualityComparer<T>.Default)) return null;
        var rows=CaptureRows(values);
        var storage=new TypedRows<T>(rows,plan,ancestry);
        return InspectionNode.Group.DeferredSequence(segment,rows.Count,storage.Row,declaredType,typedRows:storage);
    }

    internal static InspectionNode.Group? TryCreateKeyed<K>(TypedRowPlan<T>? plan,IEnumerable<T> values,
        TraversalState ancestry,PathSegment segment,Type declaredType,Func<T,K> key,
        IEqualityComparer<K> comparer,string? policyId,Func<object?,CultureInfo,string?>? standard,
        Func<object?,CultureInfo,string?>? formatter,IInspectionEquality? valuePolicy,
        MemberInfo? directMember=null,Func<T,K>? declaredGetter=null) where K:notnull
    {
        if(plan is null || plan.Members.Length==0 || plan.Members.Any(m=>!m.IsScalar())) return null;
        BclCollectionPolicies.Instance.RequireDefaultSequencePolicy(values);
        var rows=CaptureRows(values);
        var storage=new TypedRows<T>(rows,plan,ancestry);
        var policy=InspectionIdentity.CreateTyped(comparer,policyId);
        TypedColumn<T,K>? sharedKey=null;
        if(directMember is not null)
        {
            int slot=Array.FindIndex(storage.members,m=>m.Name.DeclaringType==directMember.DeclaringType &&
                StringComparer.Ordinal.Equals(m.Name.OriginalName,directMember.Name));
            if(slot>=0) sharedKey=storage.columns[slot] as TypedColumn<T,K>;
        }
        else if(declaredGetter is not null)
        {
            int slot=Array.FindIndex(storage.members,m=>Equals(m.Getter,declaredGetter));
            if(slot>=0) sharedKey=storage.columns[slot] as TypedColumn<T,K>;
        }
        K ReadKey(int i)
        {
            var row=rows[i];
            if(row is null)throw new ArgumentException("A keyed sequence element cannot be null.");
            var value=sharedKey is null?key(row):sharedKey.Getter(row);
            ArgumentNullException.ThrowIfNull(value);
            return value;
        }
        var slots=new TypedKeySlots<K>(rows.Count,ReadKey,comparer,policy,formatter,standard);
        sharedKey?.UseValidatedKeys(slots.Values);
        storage.keys=slots;
        return InspectionNode.Group.DeferredKeyed(segment,storage.keys,
            storage.Row,declaredType,valuePolicy,storage);
    }

    public T GetElement(int slot)=>rows[slot];

    private PathSegment RowSegment(int index)=>keys is null ? new PathSegment.Index(index) : keys.KeyAt(index);
    private bool Valid(T row)=>row is not null && ancestry.CanEnter(row,checkReferences);

    public Func<int,bool?>? BindPredicate(string member, Func<object?,bool> test)
    {
        int slot=plan.Layout.Find(member);
        if(slot<0) return null;
        var column=columns[slot];
        return index=>Valid(rows[index]) ? test(column.Value(index)) : null;
    }

    private InspectionNode Row(int index)
    {
        var value=rows[index];
        var segment=RowSegment(index);
        if(!Valid(value)) return plan.InspectNode(value,ancestry,segment);
        return InspectionNode.Group.DeferredObject(segment,plan.Layout,
            column=>columns[column].Node(index),typeof(T));
    }

    public ITypedRowComparison? BindComparison(ITypedRows other,InspectionPath path,int count,
        Func<int,(int Before,int After)>? match=null)
        => other is TypedRows<T> typed && ReferenceEquals(members,typed.members)
            ? new RowComparison(this,typed,path,count,match) : null;

    public ITypedRows? SelectMembers(string[] ids)
    {
        var slots = Array.ConvertAll(ids, plan.Layout.Find);
        Array.Sort(slots);
        if (slots.Length == 0 || slots[0] < 0) return null;
        for (int i = 1; i < slots.Length; i++)
            if (slots[i] == slots[i - 1]) return null;
        return slots.Length == members.Length ? this : new SelectedRows(this, slots);
    }

    private sealed class SelectedRows(TypedRows<T> source, int[] slots) : ITypedRows
    {
        private readonly TypedRows<T> rows = source;
        private readonly int[] columns = slots;

        public ITypedRowComparison? BindComparison(ITypedRows other, InspectionPath path, int count,
            Func<int, (int Before, int After)>? match = null)
            => other is SelectedRows right && ReferenceEquals(rows.members, right.rows.members)
                && columns.AsSpan().SequenceEqual(right.columns)
                ? new RowComparison(rows, right.rows, path, count, match, columns) : null;
    }

    private sealed class RowComparison : ITypedRowComparison
    {
        private readonly TypedRows<T> before,after;
        private readonly int count;
        private readonly Func<int,(int Before,int After)>? match;
        private readonly DeferredInspectionList<Change?>[] changes;
        private readonly ImmutableArray<int> order;

        internal RowComparison(TypedRows<T> before,TypedRows<T> after,InspectionPath path,int count,
            Func<int,(int Before,int After)>? match, int[]? selection = null)
        {
            this.before=before;
            this.after=after;
            this.count=count;
            this.match=match;
            // MemberIndex addresses the selected object in declaration order.
            // Column reads still address the original, shared value slots.
            order = selection is null ? before.plan.Layout.Order
                : new MemberLayout([.. selection.Select(i => before.members[i].Name)]).Order;
            changes = order.Select(slot =>
            {
                int column = selection?[slot] ?? slot;
                var left = before.columns[column];
                var right = after.columns[column];
                return new DeferredInspectionList<Change?>(count, index =>
                {
                    var (b, a) = Pair(index);
                    var equal = left.TryEqual(b, right, a)
                        ?? throw new InvalidOperationException("Inconsistent bound scalar plans.");
                    return equal ? null : new Change.Modified(path.Append(after.RowSegment(a))
                        .Append(after.members[column].Name), left.Node(b), right.Node(a));
                });
            }).ToArray();
        }

        public int MemberCount=>changes.Length;
        public int MemberIndex(int orderedMember)=>order[orderedMember];
        private (int Before,int After) Pair(int index)=>match?.Invoke(index) ?? (index,index);
        public bool SupportsRow(int index)
        {
            if(index>=count)return false;
            var (b,a)=Pair(index);
            return b>=0 && a>=0 && before.Valid(before.rows[b]) && after.Valid(after.rows[a]);
        }
        public Change? GetChange(int index,int orderedMember)=>changes[orderedMember][index];
    }
}
