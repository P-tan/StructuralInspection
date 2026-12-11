using StructuralInspection;

var left = new Model(1, [new(1,1),new(2,2)], new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["AA"] = 2 });
var right = new Model(2, [new(2,3),new(1,1)], new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["aa"] = 3 });
var before = left.Inspect();
var after = right.Inspect();
var changes = left.Diff(right).ToArray();
if (changes.Length != 4 || changes.OfType<Change.Reordered>().Count() != 1 ||
    !changes.SequenceEqual(before.Diff(after)) ||
    !after.TryGetNode(changes[0].Path, out _) ||
    !before.EnumerateScalars().Any())
    throw new InvalidOperationException("Generated, snapshot or traversal contract failed.");
var comparison = left.Compare(right);
var snapshotComparison = before.Compare(after);
if (comparison.Before != before || comparison.After != after ||
    comparison.Changes.Count != changes.Length || !changes.SequenceEqual(comparison.Changes) ||
    !ReferenceEquals(before,snapshotComparison.Before) || !ReferenceEquals(after,snapshotComparison.After) ||
    !changes.SequenceEqual(snapshotComparison.Changes))
    throw new InvalidOperationException("Comparison entry point parity failed.");
var pb=ProjectionOptions.CreateBuilder();
pb.For<Model>().Member(x=>x.Peaks).AsList();
pb.For<Model>().Member(x=>x.Map).AsEntries();
var projection=comparison.Project(pb.Build(),changesOnly:false);
var projectedPeaks=projection.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"});
var projectedBefore=projection.Before!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"});
if(projectedPeaks.Shape!=ProjectionShape.AsList ||
    !ReferenceEquals(projectedBefore.Children.First().Source,projectedPeaks.Children.Last().Source) ||
    projection.Changes.Count!=comparison.Changes.Count ||
    projection.Changes.Any(x=>!comparison.Changes.Any(c=>ReferenceEquals(c,x.Change))))
    throw new InvalidOperationException("Public projection contract failed.");
var sb=PresentationOptions.CreateBuilder();
sb.For<int>().Formatter((v,c)=>v.ToString("D3",c));
sb.For<Model>().Member(x=>x.Id).DisplayName("ID").Formatter((v,c)=>v.ToString("D3",c));
sb.For<Model>().Member(x=>x.Map).Keys<string>().Formatter((v,_)=>"key:"+v);
var presentation=sb.Build();
var context=PresentationContext.ForCulture(System.Globalization.CultureInfo.InvariantCulture);
var projectedId=projection.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Id"});
if(projectedId.GetDisplayName(context,presentation)!="ID" ||
    projectedId.GetDisplayValue(context,presentation)!="002" ||
    projectedId.GetChangeDisplay(context,presentation)?.Before!="001" ||
    projectedId.GetChangeDisplay(context,presentation)?.After!="002")
    throw new InvalidOperationException("Public presentation contract failed.");
var mapEntry=projection.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Map"}).Children.Single();
if(mapEntry.Children.First().GetDisplayValue(context,presentation)!="key:aa")
    throw new InvalidOperationException("Public key presentation failed.");
var configured = left.Compare(right,InspectionOptions.Empty);
if (configured.Changes != comparison.Changes)
    throw new InvalidOperationException("Configured comparison parity failed.");
// Concrete foreach remains allocation-free; the enumerator is our own type.
var count=0;
InspectionArray<Change>.Enumerator enumerator=comparison.Changes.GetEnumerator();
while(enumerator.MoveNext())
{
    if(!ReferenceEquals(enumerator.Current,comparison.Changes[count++]))
        throw new InvalidOperationException("InspectionArray enumeration mismatch.");
}
if(count!=comparison.Changes.Count || default(InspectionArray<Change>).GetEnumerator().MoveNext())
    throw new InvalidOperationException("InspectionArray enumeration count/default mismatch.");
#if !NATIVE_AOT_PROBE
foreach(var scopeType in new[] {typeof(PresentationTypeOptions<double>),typeof(PresentationMemberOptions<double>),
    typeof(PresentationCollectionScope<double>)})
{
    if(scopeType.GetMethods().Any(m=>m.Name=="Formatter"&&m.IsGenericMethod ||
        m.Name=="KeyFormatter" || m.Name=="UseDefaultKeyFormatter"))
        throw new InvalidOperationException("Typed presentation scope exposes unrestricted formatting.");
}
foreach(var builderType in new[] {typeof(InspectionOptionsBuilder),typeof(ProjectionOptionsBuilder),typeof(PresentationOptionsBuilder),typeof(ScalarChangeDisplay)})
    if(builderType.GetConstructors().Length!=0)
        throw new InvalidOperationException("Unexpected public constructor.");
if(typeof(ProjectedNode).GetProperty("Value") is not null ||
    typeof(ProjectionSource).GetProperty("HasChanges") is not null ||
    typeof(ScalarChangeDisplay).GetProperty("Before")!.SetMethod is not null ||
    typeof(ScalarChangeDisplay).GetProperty("After")!.SetMethod is not null)
    throw new InvalidOperationException("Unexpected public result implementation detail.");
if (ReflectionInspection.Compare(left,right).Changes != comparison.Changes)
    throw new InvalidOperationException("Reflection comparison parity failed.");
if (before != ReflectionInspection.Inspect(left) || after != ReflectionInspection.Inspect(right) ||
    !changes.SequenceEqual(ReflectionInspection.Diff(left,right)))
    throw new InvalidOperationException("Reflection parity failed.");
#endif
var late = new Probe(2);
var first = new Probe(1).Diff(late);
if (late.Reads() != 0 || !first.Any() || late.Reads() != 1)
    throw new InvalidOperationException("Direct Diff evaluated more than the first changed member.");
var localized = new LocalizedMethod(new(5)).Inspect().Project()!.Children.Single();
var ja = PresentationContext.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("ja-JP"));
var en = PresentationContext.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("en-US"));
if (localized.GetDisplayName(ja)!="PumpFlow" || localized.GetDisplayName(en)!="Pump Flow")
    throw new InvalidOperationException("Generated localized flatten attribute failed.");
var flattenBuilder=ProjectionOptions.CreateBuilder();
flattenBuilder.For<LocalizedMethod>().Member(x=>x.Pump).FlattenWithName(c=>c.TwoLetterISOLanguageName=="ja"?"・":"!");
var dynamicRow=new LocalizedMethod(new(5)).Inspect().Project(flattenBuilder.Build())!.Children.Single();
if (dynamicRow.GetDisplayName(ja)!="Pump・Flow" || dynamicRow.GetDisplayName(en)!="Pump!Flow")
    throw new InvalidOperationException("Dynamic localized flatten failed.");
Console.WriteLine("Independent v3 consumer passed.");

[GenerateInspection]
public sealed record Model(int Id, IReadOnlyList<Peak> Peaks, IReadOnlyDictionary<string,int> Map);
public sealed record Peak([property:InspectionKey] int Key, int Value);

[GenerateInspection]
public sealed class Probe(int value)
{
    private int reads;
    public int A { get { reads++; return value; } }
    public int Z => throw new InvalidOperationException("Unnecessary getter.");
    public int Reads() => reads;
}

[GenerateInspection]
public sealed record LocalizedMethod(
    [property:ProjectionFlatten(ComposeName=true,SeparatorResourceKey="Join",SeparatorResourceType=typeof(LocalizedResources))]
    LocalizedPump Pump);
public sealed record LocalizedPump(int Flow);
public static class LocalizedResources
{
    public static System.Resources.ResourceManager ResourceManager { get; } = new SeparatorManager();
    private sealed class SeparatorManager : System.Resources.ResourceManager
    {
        public override string? GetString(string name,System.Globalization.CultureInfo? culture)
            => name=="Join" ? culture?.TwoLetterISOLanguageName=="ja" ? "" : " " : null;
    }
}
