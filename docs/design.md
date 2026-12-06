# StructuralInspection design contract

## Scope

.NET 10 runtime; netstandard2.0 Roslyn incremental generator. The runtime depends on ValueCollections. No runtime reflection, mandatory model interface or generic persistence format. The generator traverses public readable instance properties of supported records, scalars and read-only collections. GenerateInspection declares a root. InspectionIgnore excludes a property, InspectionAtomic retains a value without traversal, InspectionId defines a stable member ID, InspectionKey identifies a keyed element.

## Input and equality contract

Stable acyclic snapshots with side-effect-free getters are required. Read-only interfaces do not ensure immutability. Atomic values, keys and comparer instances must remain immutable; comparer equality/hash must be coherent. For default atomic values and keys, typed EqualityComparer<T>.Default, object.Equals and GetHashCode must agree (the .NET equality contract); malformed custom equality implementations are outside the supported domain. Unsupported model shapes fail at compile time; unknown runtime map/set policies fail explicitly. Arbitrary polymorphism and arbitrary-depth stack safety are not supported. Reference-identical immutable values short-circuit comparison; no deep equality pre-pass. Partial enumeration does not validate unvisited values.

### Collection domains

- Record and sequence use ordered equality. Positional sequence matching does not infer moves or insertion identity.
- A keyed sequence uses one non-null unique InspectionKey; surviving keys changing relative order produce Reordered. InspectionKey cannot be combined with a nondefault element comparer.
- Map and Set are unordered. OrderedMap preserves insertion order. Known BCL and ValueCollections policies determine key matching, not display strings. Supported sorted BCL policies are limited to default non-string order (caller must ensure coherence) and ordinal string policies.
- Stack, Queue and Deque retain distinct ordered semantic kinds when erased to IReadOnlyCollection. List/array share Sequence. A known nonsequence value domain or set erased to a sequence is rejected; declare its semantic interface or use InspectionAtomic.
- MultiMap is an unordered map of distinct pairs with nested set groups; typed MultiMap is distinct from Map. An erased multimap is rejected.
- PriorityQueue is ordered by dequeue order with FIFO ties and duplicates, with Element and Priority child paths; matching is positional. Erased priority queues are rejected.

Explicit nondefault equality on a collection value applies atomically to that value instead of member traversal. Comparer identity is reference identity, including empty groups. A change of semantic domain or comparer policy yields a whole-group Modified. Group exposes CustomKeyComparer, CustomValueComparer and OrderingComparer; Scalar/Element expose CustomEqualityComparer and CustomEqualityType. Change.PolicyChanges identifies domain, key/value equality and ordering changes independently of display. These objects are process-local, not portable serialized policy IDs.

## Result model and laziness

ValueTree is Scalar or Group. Group.Children is a ValueArray<NamedValue>; NamedValue combines a PathSegment and value. GroupKind distinguishes collection and record domains. Map/Set/MultiMap equality is independent of presentation order. Group children are non-null, have unique PathSegment identities and use default NamedValue equality. Public Group construction validates these invariants; generated keyed and positional traversal enforce them while building. Scalar.Value, Element.Key, Member.Id, Index.Position, NamedValue and Change properties are get-only, so record copies cannot retain incompatible comparison or presentation metadata when their values change. Construct a new node to change its value. Member IDs are nonblank, keys are non-null, indices are nonnegative. Change construction requires absent Before for Added, absent After for Removed, and both present for Modified/Reordered; only Added/Removed may carry their respective indices. Reordered requires two Sequence groups of surviving keys. Paths use the default PathSegment comparer; an empty path identifies the root. Non-null typed path segments and stable value objects are a caller obligation. Paths use a leaf-first persistent ValueStack<PathSegment>; RootFirst returns display order. Member identity is stable ID; Element identity follows its key policy. Change has Added/Removed/Modified/Reordered, path, before/after trees and optional indices. Null Before/After is absence, Scalar(null) a present null. Reordered reports surviving keys, not a patch.

Inspect materializes a tree. Diff returns a deferred IEnumerable<Change>; each enumeration retraverses the snapshots and projects changed values. Any and Take may stop early; iterators are disposed. Keyed traversal builds indexes before yielding. Exceptions can occur during enumeration. Retain results explicitly by materializing. No arbitrary patch, undo history or serialization schema.

## Display and localization

Display metadata never participates in value identity. Member.Id defaults to fully qualified declaring type plus property name; use InspectionId for explicit stable IDs. DisplayAttribute defines literal names or accessible public static string resource properties. Add the relevant .resx files to AdditionalFiles for neutral and translation key validation. Diagnostics SI001–SI005 cover unsupported model shape, invalid resource, missing key, absent resource verification and invalid formatting. SI004 is a warning by default; repository warnings are errors.

GetDisplayName and GetDisplayValue accept explicit CultureInfo. Enum labels may use DisplayAttribute; flags expand into individual set bits unless InspectionAtomic. Raw scalar values remain typed. Default floating-point display uses round-trip formatting; decimal and time/date types preserve precision using standard formats. InspectionFormatter (typed static interface) and DisplayFormat apply presentation only at value, element or key scope as applicable. GetScalarDisplay detects custom display collisions and falls back to standard formatting without hiding a Change; standard collision is flagged separately. See [usage](usage.md).

## Performance and validation

Positional traversal is linear; keyed traversal is expected O(n+m) plus child comparisons; hash collisions can degrade it. Shared immutable references and deferred paths reduce work. Static generated Member descriptors resolve display at use time; optional metadata preserves the default no-metadata allocation path. Custom policies and formatting add allocations. Full materialization costs more than short-circuit enumeration; no universal timing guarantee. [Benchmarks](../benchmarks/DiffBenchmarks/README.md) contain measurements, not contract thresholds.

The [repository harness](../AGENTS.md) specifies SemVer, strict build and deterministic contract tests, compiler diagnostics, package validation, compatibility gates and documentation. The generator and its runtime contract are verified through a packed consumer. Depth and finite-domain coverage do not prove arbitrary-depth or universal correctness.
