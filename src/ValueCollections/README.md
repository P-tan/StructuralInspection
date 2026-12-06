# ValueCollections (v0 exploration)

An independent .NET 10 library over System.Collections.Immutable. No StructuralInspection dependency. Persistent updates preserve old instances; constructor inputs are snapshotted, not deep-cloned. Element/key/value equality and hash codes must be stable. No custom comparers in v0: all implementations use EqualityComparer<T>.Default. This is intentional to preserve reflexivity, symmetry, transitivity and consistent hashes.

| Interface | Concrete implementation | Equality domain |
|---|---|---|
| IValueList<T> | ValueList<T>, ValueArray<T> | Ordered sequence |
| IValueArray<T> : IValueList<T> | ValueArray<T> | Same ordered sequence |
| IValueStack<T> | ValueStack<T> | Top to bottom |
| IValueQueue<T> | ValueQueue<T> | Dequeue order |
| IValueSet<T> | ValueSet<T> | Unordered unique elements |
| IValueDictionary<K,V> | ValueDictionary<K,V> | Unordered key/value associations |

IValueCollection<T> is a marker plus IReadOnlyCollection<T>, not an equality domain. Compare within a specific domain; list and array are intentionally equal across concrete implementations, while stack, queue, set, and map are separate. All domain implementations (including third-party ones) must implement IEquatable<domain>, object.Equals, and GetHashCode consistently using ValueEquality. Equality against unrelated collections is false. An interface variable's == operator is still C# reference equality; use Equals or EqualityComparer<domain>.Default instead. Concrete same-type operators use value equality. No hash value is promised to be stable across processes.

```csharp
IValueList<int> a = new ValueArray<int>(new[] { 1, 2 });
IValueList<int> b = new ValueList<int>(new[] { 1, 2 });
Console.WriteLine(a.Equals(b)); // true
IValueStack<string> path = ValueStack<string>.Empty.Push("root").Push("leaf");
var parent = path.Pop(); // path unchanged
```

Stack Push/Pop use ImmutableStack and O(1) count tracking; queue uses ImmutableQueue; lists use ImmutableArray or ImmutableList; set/map use hash-based immutable collections. Ordered equality/hash are O(n), set/map equality uses membership lookups and order-independent hashes. No hash caching or custom persistence internals until measured. ValueArray updates copy array storage. Empty is a valid singleton; null is distinct. Source constructors for stacks interpret input in top-to-bottom order. There is no implicit conversion to mutable collections, no mutable builder, and no deep freeze. Further bulk-operation APIs, builders, and performance tuning should be driven by requirements and benchmarks.

This project is staged in StructuralInspection for review because repository creation is unavailable to the current GitHub connector. It can be moved to its own repository without changing its source or dependencies. StructuralInspection is not yet referencing it.
