using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;

namespace StructuralInspection.Generated;

// A single-side typed cache owned by the actual inspection tree. Comparisons
// can use it without creating row or scalar nodes for equal rows. No separate
// model is evaluated for comparison or later inspection.
internal interface IIntegratedColumn
{
    bool? TryEqual(int index,IIntegratedColumn other,int otherIndex);
    InspectionNode Node(int index);
}

internal interface IIntegratedTypedColumn<TValue>
{
    TValue Read(int index);
}

internal sealed class IntegratedColumn<TSource,TValue> : IIntegratedColumn, IIntegratedTypedColumn<TValue>
{
    private readonly GeneratedPlan<TValue> plan;
    private readonly DeferredInspectionList<TValue> values;
    private readonly DeferredInspectionList<InspectionNode> nodes;

    internal IntegratedColumn(PathSegment.Member name,Func<TSource,TValue> getter,
        GeneratedPlan<TValue> plan,IReadOnlyList<TSource> rows)
    {
        this.plan=plan;
        values=new(rows.Count,i=>getter(rows[i]));
        nodes=new(rows.Count,i=>plan.InspectNode(values[i],new TraversalState(),name));
    }

    public bool? TryEqual(int index,IIntegratedColumn other,int otherIndex)
        =>other is IntegratedColumn<TSource,TValue> typed && ReferenceEquals(plan,typed.plan)
            ? plan.ScalarEquals?.Invoke(values[index],typed.values[otherIndex]) : null;
    public InspectionNode Node(int index)=>nodes[index];
    public TValue Read(int index) => values[index];
}

internal sealed class IntegratedRows<T> : IIntegratedRows
{
    private readonly IReadOnlyList<T> rows;
    private readonly GeneratedPlan<T> plan;
    private readonly TraversalState ancestry;
    private readonly BoundGeneratedMember<T>[] members;
    private readonly IIntegratedColumn[] columns;
    private readonly int[] order;
    private readonly ImmutableArray<PathSegment.Member> names;
    private ImmutableArray<PathSegment.Key> keys;
    private static readonly bool TrackReference=!typeof(T).IsValueType;

    private IntegratedRows(IReadOnlyList<T> rows,GeneratedPlan<T> plan,
        TraversalState ancestry,BoundGeneratedMember<T>[] members)
    {
        this.rows=rows;
        this.plan=plan;
        this.ancestry=ancestry;
        this.members=members;
        columns=members.Select(m=>m.IntegratedColumnFactory!(rows)).ToArray();
        order=Enumerable.Range(0,members.Length).OrderBy(i=>members[i].Name.Id,StringComparer.Ordinal).ToArray();
        names=members.Select(m=>m.Name).ToImmutableArray();
    }

    internal static InspectionNode.Group? TryCreate(GeneratedPlan<T> plan,
        IReadOnlyCollection<T> values,TraversalState ancestry,PathSegment segment,Type declaredType)
    {
        var members=plan.ObjectMembers?.Invoke();
        if(members is null || members.Length==0 ||
            members.Any(m=>m.SupportsIntegratedColumn?.Invoke()!=true))
            return null;
        var policies=BclCollectionPolicies.Instance;
        if(policies.SequenceKind(values)!=GroupKind.Sequence ||
            !ReferenceEquals(policies.SequencePolicy(values),EqualityComparer<T>.Default))
            return null;
        // Non-indexable input uses the existing generic lazy path. No scan
        // of an indexable input is required to choose the specialization.
        if(values is not IReadOnlyList<T> rows)return null;
        var storage=new IntegratedRows<T>(rows,plan,ancestry,members);
        return InspectionNode.Group.DeferredSequence(segment,rows.Count,storage.Row,
            declaredType,integratedRows:storage);
    }

    internal static InspectionNode.Group? TryCreateKeyed<TKey>(GeneratedPlan<T> plan,
        IReadOnlyCollection<T> values, TraversalState ancestry, PathSegment segment, Type declaredType,
        Func<T,TKey> key, IEqualityComparer<TKey> comparer, string? policyId,
        Func<object?,CultureInfo,string?>? standard, Func<object?,CultureInfo,string?>? formatter,
        MemberInfo? directMember, Func<T,TKey>? declaredGetter) where TKey : notnull
    {
        var members = plan.ObjectMembers?.Invoke();
        if (members is null || members.Length == 0 ||
            members.Any(m => m.SupportsIntegratedColumn?.Invoke() != true) ||
            values is not IReadOnlyList<T> rows) return null;

        BclCollectionPolicies.Instance.RequireDefaultSequencePolicy(values);
        var storage = new IntegratedRows<T>(rows, plan, ancestry, members);
        var policy = InspectionIdentity.CreateTyped(comparer, policyId);
        IIntegratedTypedColumn<TKey>? sharedKey = null;
        if (directMember is not null)
        {
            int index = Array.FindIndex(members, m => m.Name.DeclaringType == directMember.DeclaringType &&
                StringComparer.Ordinal.Equals(m.Name.OriginalName, directMember.Name));
            if (index >= 0) sharedKey = storage.columns[index] as IIntegratedTypedColumn<TKey>;
        }

        else if (declaredGetter is not null)
        {
            // Only reuse an actual equal delegate, never infer a member from
            // the key's value or generated method name.
            int index = Array.FindIndex(members, m => Equals(m.Getter, declaredGetter));
            if (index >= 0) sharedKey = storage.columns[index] as IIntegratedTypedColumn<TKey>;
        }

        var identities = ImmutableArray.CreateBuilder<PathSegment.Key>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row is null) throw new ArgumentException("A keyed sequence element cannot be null.");
            var value = sharedKey is null ? key(row) : sharedKey.Read(i);
            ArgumentNullException.ThrowIfNull(value);
            identities.Add(new(value, policy, formatter, standard));
        }
        storage.keys = identities.MoveToImmutable();
        return InspectionNode.Group.DeferredKeyedForProbe(segment, GroupKind.KeyedSequence,
            storage.keys, policy, storage.Row, declaredType, plan.ExplicitScalarPolicy, storage);
    }

    private PathSegment RowSegment(int index)
        => keys.IsDefault ? new PathSegment.Index(index) : keys[index];

    private bool Valid(T row)
        =>row is not null && ancestry.CanEnterForProbe(row,TrackReference);

    private InspectionNode Row(int index)
    {
        var value=rows[index];
        var segment=RowSegment(index);
        if(!Valid(value))
            return plan.InspectNode(value,ancestry.ForkForChild(),segment);
        return InspectionNode.Group.DeferredObjectForProbe(segment,names,
            column=>columns[column].Node(index),typeof(T));
    }

    public IIntegratedRowComparison? BindComparison(IIntegratedRows other, InspectionPath path, int count,
        Func<int, (int Before, int After)>? match = null)
        => other is IntegratedRows<T> typed && ReferenceEquals(members, typed.members)
            ? new RowComparison(this, typed, path, count, match) : null;

    private sealed class RowComparison : IIntegratedRowComparison
    {
        private readonly IntegratedRows<T> before, after;
        private readonly int count;
        private readonly Func<int, (int Before, int After)>? match;
        private readonly DeferredInspectionList<Change?>[] changes;

        internal RowComparison(IntegratedRows<T> before, IntegratedRows<T> after,
            InspectionPath path, int count, Func<int, (int Before, int After)>? match)
        {
            this.before = before;
            this.after = after;
            this.count = count;
            this.match = match;
            changes = before.order.Select(column =>
                new DeferredInspectionList<Change?>(count, index =>
                {
                    var (b, a) = Pair(index);
                    var left = before.columns[column];
                    var right = after.columns[column];
                    var equal = left.TryEqual(b, right, a)
                        ?? throw new InvalidOperationException("Inconsistent bound scalar plans.");
                    return equal ? null : new Change.Modified(
                        path.Append(after.RowSegment(a)).Append(after.members[column].Name),
                        left.Node(b), right.Node(a));
                })).ToArray();
        }

        public int MemberCount => changes.Length;
        public int MemberIndex(int orderedMember) => before.order[orderedMember];
        private (int Before, int After) Pair(int index) => match?.Invoke(index) ?? (index, index);
        public bool SupportsRow(int index)
        {
            if (index >= count) return false;
            var (b, a) = Pair(index);
            return b >= 0 && a >= 0 && before.Valid(before.rows[b]) && after.Valid(after.rows[a]);
        }
        public Change? GetChange(int index, int orderedMember) => changes[orderedMember][index];
    }
}
