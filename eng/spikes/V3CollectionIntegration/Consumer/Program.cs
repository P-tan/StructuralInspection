using CollectionIntegrationSpike;
using CollectionIntegrationSpike.ValueCollectionsAdapter;
using ValueCollections;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Reject(Action action, string message)
{
    try { action(); }
    catch (NotSupportedException) { return; }
    throw new InvalidOperationException(message);
}

var policies = Policies.Instance;
var comparer = StringComparer.OrdinalIgnoreCase;
#if !NATIVE_AOT_PROBE
// Check the original managed Core assembly before trimming. Native AOT
// validates the same behavioral cases, not the post-trimming reference list.
Check(!typeof(CoreProbe).Assembly.GetReferencedAssemblies().Any(a => a.Name == "ValueCollections"),
    "Core assembly has a ValueCollections reference.");
Console.WriteLine("Managed Core assembly reference audit passed.");
#endif
IReadOnlyCollection<string> before = new ValueArray<string>(["a"], comparer);
IReadOnlyCollection<string> after = new ValueList<string>(["A"], comparer);
Check(CoreProbe.SequenceEqual(before, after, policies), "Erased sequence comparer was lost.");
Check(!CoreProbe.SequenceEqual(before, after, null), "The no-adapter boundary must be characterized.");
Check(CoreProbe.SequenceEqual(new[] { 1, 2 }, new[] { 1, 2 }, policies), "BCL fallback failed.");
Reject(() => CoreProbe.SequenceEqual(new ValueSet<int>([1]), new[] { 1 }, policies), "Erased set was accepted.");
Reject(() => CoreProbe.SequenceEqual(new ValuePriorityQueue<int,int>([(1,1)]), new[] { (1,1) }, policies),
    "Erased priority queue was accepted.");

IReadOnlyDictionary<string,string> left = new ValueOrderedDictionary<string,string>([new("a","X"),new("b","Y")], comparer, comparer);
IReadOnlyDictionary<string,string> right = new ValueOrderedDictionary<string,string>([new("B","y"),new("A","x")], comparer, comparer);
Check(CoreProbe.MapChanges(left,right,policies).SequenceEqual(["Reordered"]), "Ordered map semantics failed.");
Reject(() => CoreProbe.MapChanges(left,right,null), "Unknown map policy was silently accepted.");
Check(CoreProbe.MapChanges(new Dictionary<string,int>{{"a",1}}, new Dictionary<string,int>{{"a",2}}, policies)
    .SequenceEqual(["Modified"]), "BCL map fallback failed.");

IReadOnlySet<string?> setBefore = new ValueSet<string?>([null,"a"], comparer);
IReadOnlySet<string?> setAfter = new ValueSet<string?>([null,"A"], comparer);
Check(CoreProbe.SetChanges(setBefore,setAfter,policies).SequenceEqual(["Modified"]), "Set membership or scalar semantics failed.");

var multiBefore = new ValueMultiMap<string,string>([new("a","x")], comparer, comparer);
var multiAfter = new ValueMultiMap<string,string>([new("A","X")], comparer, comparer);
var mb = Policies.MultiMap(multiBefore);
var ma = Policies.MultiMap(multiAfter);
Check(ReferenceEquals(mb.Entries, multiBefore), "Multimap adapter copied the collection.");
Check(CoreProbe.MultiMapChanges(mb,ma,policies).SequenceEqual(["Modified"]), "Multimap set semantics failed.");
Check(CoreProbe.MultiMapChanges(Policies.MultiMap(new ValueMultiMap<string,string>([],comparer,comparer)),
    Policies.MultiMap(ValueMultiMap<string,string>.Empty),policies).SequenceEqual(["Modified"]), "Empty multimap policy loss.");

var queueBefore = new ValuePriorityQueue<string,string>([("first","a"),("second","A"),("last","b")], comparer, comparer, comparer);
var queueAfter = new ValuePriorityQueue<string,string>([("FIRST","A"),("SECOND","a"),("LAST","B")], comparer, comparer, comparer);
var qb = Policies.Priority(queueBefore);
var qa = Policies.Priority(queueAfter);
Check(ReferenceEquals(qb.Entries,queueBefore), "Priority adapter copied the collection.");
Check(qb.Entries.Select(x => x.Element).SequenceEqual(["first","second","last"]), "FIFO tie order lost.");
Check(CoreProbe.PriorityChanges(qb,qa).Length == 0, "Priority comparer loss.");
var reverse = Comparer<string>.Create((a,b) => comparer.Compare(b,a));
Check(CoreProbe.PriorityChanges(Policies.Priority(new ValuePriorityQueue<string,string>([],comparer,comparer,comparer)),
    Policies.Priority(new ValuePriorityQueue<string,string>([],reverse,comparer,comparer))).SequenceEqual(["Modified"]),
    "Empty priority ordering change lost.");
Console.WriteLine("Typed cross-assembly collection integration passed.");
Console.WriteLine("Boundary: erased arbitrary sequences without a provider use default equality; production contract remains unresolved.");
