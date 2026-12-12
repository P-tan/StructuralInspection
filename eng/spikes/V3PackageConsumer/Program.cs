using StructuralInspection;
using System.Reflection;

// The consumer references [$(Version)] and uses the SDK's default numeric version.
var packageVersion = Assembly.GetExecutingAssembly().GetName().Version!;
var expectedIdentity = new Version(packageVersion.Major, 0, 0, 0);
var runtime = typeof(InspectionNode).Assembly;
if (runtime.GetName().Version != expectedIdentity)
    throw new InvalidOperationException($"Expected {expectedIdentity}, loaded {runtime.FullName}.");
#if !NATIVE_AOT_PROBE
var fileVersion = runtime.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
if (fileVersion != packageVersion.ToString())
    throw new InvalidOperationException($"Expected file version {packageVersion}, found {fileVersion}.");
#endif

CompareResolution.Verify();
FieldChains.Verify(Chromatogram.CreateFieldCatalog());
SelectedReport.Verify(Orders.CreateFieldCatalog());
PeakReading.Verify(Model.CreateFieldCatalog(), PeakReading.CreateFieldCatalog());
#if !NATIVE_AOT_PROBE
FieldChains.Verify(ReflectionInspection.CreateFieldCatalog<Chromatogram>(new("chromatogram")));
SelectedReport.Verify(ReflectionInspection.CreateFieldCatalog<Orders>(new("orders")));
PeakReading.Verify(ReflectionInspection.CreateFieldCatalog<Model>(new("model")),
    ReflectionInspection.CreateFieldCatalog<PeakReading>(new("derived")));
#endif

var catalog = Model.CreateFieldCatalog();
if (!catalog.TryGetField(new(new("model"), new("auto:m:Peaks/e/m:Value")), out var peakValue) ||
    peakValue.Parent?.FieldId.Value != "auto:m:Peaks/e" || peakValue.ValueType != typeof(int) ||
    !catalog.TryGetField(new(catalog.Id, new("fixed")), out var fixedField) ||
    fixedField.GetDisplayName(PresentationContext.Current) != "Id")
    throw new InvalidOperationException("Generated field catalog contract failed.");

var left = new Model(1, [new(1,1),new(2,2)], new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["AA"] = 2 });
var right = new Model(2, [new(2,3),new(1,1)], new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) { ["aa"] = 3 });
// Exercise typed runtime definitions and origin lookup in the trimmed Native AOT consumer too.
var calls = 0;
var computed = FieldCatalog<Model>.Define(new("computed"), fields =>
    fields.Field(new("double"), model => { calls++; return model.Id * 2; }, _ => "Double"));
var column = new FieldReference(computed.Id, new("double"));
var prepared = computed.Prepare(new FieldSelection(column));
var computedDiff = computed.Restore(prepared.Export()).CompareStructure(left, right);
if (calls != 0 || computedDiff.Changes.Single() is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 2 }, After: InspectionNode.Scalar { Value: 4 } } modified ||
    !computed.TryGetField(modified, out var logged) || logged.Reference != column)
    throw new InvalidOperationException("Dynamic column comparison or lookup failed.");
var clicked = computedDiff.Project().EnumerateRows().Single(row => row.After?.DirectChange is Change.Modified).After!;
if (!computed.TryGetField(clicked, out var visible) || visible.Reference != column ||
    catalog.TryGetField(clicked, out _) || calls != 2)
    throw new InvalidOperationException("Projected field lookup failed or re-evaluated the column.");

var peaks = new FieldReference(catalog.Id, new FieldId("auto:m:Peaks"));
if (!catalog.TryGetField(peaks, out var peakList) ||
    peakList.Repetition is not { Kind: GroupKind.KeyedSequence } repeat ||
    repeat.KeyType != typeof(int) || repeat.ElementType != typeof(Peak) || peakValue.Repetition is not null)
    throw new InvalidOperationException("Invalid repeat metadata.");
var selected = catalog.Prepare(new FieldSelection(peakValue.Reference, ElementSelector.ByKey(peaks, 2)));
if (selected.Read(left).Single() is not FieldValue.Present { Scalar.Value: 2 } ||
    selected.Read(right).Single() is not FieldValue.Present { Scalar.Value: 3 } ||
    selected.CompareStructure(left, right).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("Selected field read or comparison failed.");
var matching = catalog.Prepare(new FieldSelection(peakValue.Reference,
    ElementSelector.Where<int>(peaks, peakValue.Reference, value => value >= 3)));
var formatted = catalog.Prepare(new FieldSelection(peakValue.Reference,
    ElementSelector.WhereDisplayValue(peaks, peakValue.Reference,
        PresentationContext.ForCulture(System.Globalization.CultureInfo.InvariantCulture), text => text == "2")));
var mapKeys = catalog.Prepare(new FieldSelection(new(catalog.Id, new("auto:m:Map/k")),
    ElementSelector.All(new(catalog.Id, new("auto:m:Map")))));
if (matching.Read(left).Any() || matching.CompareStructure(left, right).Changes.Single() is not Change.Modified ||
    formatted.Read(left).Single() is not FieldValue.Present { Scalar.Value: 2 } ||
    mapKeys.CompareStructure(left, right).HasChanges)
    throw new InvalidOperationException("Predicate selection or key membership comparison failed.");

var view = ModelReport.CreateFieldCatalog();
var reportField = ModelReport.Fields.DoubleId;
var independent = view.MapSource<Model>(model => new ModelReport(model.Id)).Prepare(reportField);
var merged = catalog.Extend(view, model => new ModelReport(model.Id));
var extended = merged.Prepare(Model.Fields.Id, reportField);
var typedRows = Model.Fields.Peaks;
var saved = merged.Prepare(typedRows.ByKey(2).Value, reportField).Export();
if (merged.Restore(saved).CompareStructure(left, right).Changes.Count() != 2)
    throw new InvalidOperationException("Typed selections from independent assemblies failed to round-trip.");
if (independent.Read(left).Single() is not FieldValue.Present { Scalar.Value: 2 } ||
    extended.Read(right).Last() is not FieldValue.Present { Scalar.Value: 4 } ||
    extended.CompareStructure(left, right).Changes.Count() != 2)
    throw new InvalidOperationException("View mapping or extension failed.");
var before = left.Inspect();
var after = right.Inspect();
var changes = left.CompareStructure(right).Changes.ToArray();
if (changes.Length != 4 || changes.OfType<Change.Reordered>().Count() != 1 ||
    !changes.SequenceEqual(before.CompareStructure(after).Changes) ||
    !after.TryGetNode(changes[0].Path, out _) ||
    !before.EnumerateScalars().Any())
    throw new InvalidOperationException("Generated, snapshot or traversal contract failed.");
var comparison = left.CompareStructure(right);
var snapshotComparison = before.CompareStructure(after);
if (comparison.Before != before || comparison.After != after ||
    comparison.Changes.Count() != changes.Length || !changes.SequenceEqual(comparison.Changes) ||
    !ReferenceEquals(before,snapshotComparison.Before) || !ReferenceEquals(after,snapshotComparison.After) ||
    !changes.SequenceEqual(snapshotComparison.Changes))
    throw new InvalidOperationException("Comparison entry point parity failed.");
var pb=ProjectionConfiguration.CreateBuilder();
pb.For<Model>().Member(x=>x.Peaks).AsList();
pb.For<Model>().Member(x=>x.Map).AsEntries();
var projection=comparison.Project(pb.Build(),changesOnly:false);
var projectedPeaks=projection.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"});
var projectedBefore=projection.Before!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Peaks"});
if(projectedPeaks.Shape!=ProjectionShape.AsList ||
    !ReferenceEquals(projectedBefore.Children.First().Source,projectedPeaks.Children.Last().Source) ||
    projection.Changes.Count()!=comparison.Changes.Count() ||
    projection.Changes.Any(x=>!comparison.Changes.Any(c=>ReferenceEquals(c,x.Change))))
    throw new InvalidOperationException("Public projection contract failed.");
var sb=PresentationConfiguration.CreateBuilder();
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
var fieldReference = new FieldReference(new CatalogId("method"), new FieldId("area"));
if (fieldReference != new FieldReference(new("method"), new("area")))
    throw new InvalidOperationException("Field reference equality failed.");
var reportConfiguration = new RenderConfiguration
{
    Layout = new RenderLayout.Grouped { Depth = 1 },
    ValueLayout = new ComparisonValueLayout.Inline(),
    ChangedSubtrees = new SubtreeExpansion.DepthLimited(1),
    Presentation = presentation,
    Labels = culture => RenderLabelSet.FromCulture(culture) with { Item = "Field" },
    PathFormat = culture => PathFormatConfiguration.FromCulture(culture)
};
using var markdown = new StringWriter { NewLine = "\n" };
using var html = new StringWriter { NewLine = "\n" };
projection.WriteMarkdown(markdown, context, reportConfiguration);
projection.WriteHtml(html, context, reportConfiguration);
if (markdown.ToString() != projection.RenderMarkdown(context, reportConfiguration) ||
    html.ToString() != projection.RenderHtml(context, reportConfiguration) ||
    !markdown.ToString().Contains("| Field | Value | Change |") ||
    !html.ToString().Contains("<th scope=\"col\">Field</th>") ||
    comparison.RenderMarkdown(context) != comparison.Project().RenderMarkdown(context) ||
    before.RenderHtml(context) != before.Project()!.RenderHtml(context))
    throw new InvalidOperationException("Renderer package contract failed.");
var mapEntry=projection.After!.Children.Single(x=>x.Origin.Node.Segment is PathSegment.Member {Id:"Map"}).Children.Single();
if(mapEntry.Children.First().GetDisplayValue(context,presentation)!="key:aa")
    throw new InvalidOperationException("Public key presentation failed.");
var configured = left.CompareStructure(right,InspectionConfiguration.Empty);
if (!configured.Changes.SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Configured comparison parity failed.");
// Comparison owns the shared event stream; repeated enumeration must retain identity.
var cached=comparison.Changes.ToArray();
if(!comparison.HasChanges || !cached.Zip(comparison.Changes).All(p=>ReferenceEquals(p.First,p.Second)) ||
    cached.Length!=comparison.Changes.Count() || default(InspectionArray<Change>).GetEnumerator().MoveNext())
    throw new InvalidOperationException("Comparison cache or InspectionArray default mismatch.");
#if !NATIVE_AOT_PROBE
foreach(var scopeType in new[] {typeof(PresentationTypeScope<double>),typeof(PresentationMemberScope<double>),
    typeof(PresentationCollectionScope<double>)})
{
    if(scopeType.GetMethods().Any(m=>m.Name=="Formatter"&&m.IsGenericMethod ||
        m.Name=="KeyFormatter" || m.Name=="UseDefaultKeyFormatter"))
        throw new InvalidOperationException("Typed presentation scope exposes unrestricted formatting.");
}
foreach(var builderType in new[] {typeof(InspectionConfigurationBuilder),typeof(ProjectionConfigurationBuilder),typeof(PresentationConfigurationBuilder),typeof(ScalarChangeDisplay)})
    if(builderType.GetConstructors().Length!=0)
        throw new InvalidOperationException("Unexpected public constructor.");
if(typeof(ProjectedNode).GetProperty("Value") is not null ||
    typeof(ProjectionSource).GetProperty("HasChanges") is not null ||
    typeof(ScalarChangeDisplay).GetProperty("Before")!.SetMethod is not null ||
    typeof(ScalarChangeDisplay).GetProperty("After")!.SetMethod is not null)
    throw new InvalidOperationException("Unexpected public result implementation detail.");
if (!ReflectionInspection.CompareStructure(left,right).Changes.SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Reflection comparison parity failed.");
if (before != ReflectionInspection.Inspect(left) || after != ReflectionInspection.Inspect(right) ||
    !changes.SequenceEqual(ReflectionInspection.CompareStructure(left,right).Changes))
    throw new InvalidOperationException("Reflection parity failed.");
#endif
var late = new Probe(2);
var first = new Probe(1).CompareStructure(late).Changes;
if (late.Reads() != 0 || !first.Any() || late.Reads() != 1)
    throw new InvalidOperationException("Direct Diff evaluated more than the first changed member.");
var localized = new LocalizedMethod(new(5)).Inspect().Project()!.Children.Single();
var ja = PresentationContext.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("ja-JP"));
var en = PresentationContext.ForCulture(System.Globalization.CultureInfo.GetCultureInfo("en-US"));
if (localized.GetDisplayName(ja)!="PumpFlow" || localized.GetDisplayName(en)!="Pump Flow")
    throw new InvalidOperationException("Generated localized flatten attribute failed.");
var flattenBuilder=ProjectionConfiguration.CreateBuilder();
flattenBuilder.For<LocalizedMethod>().Member(x=>x.Pump).FlattenWithName(c=>c.TwoLetterISOLanguageName=="ja"?"・":"!");
var dynamicRow=new LocalizedMethod(new(5)).Inspect().Project(flattenBuilder.Build())!.Children.Single();
if (dynamicRow.GetDisplayName(ja)!="Pump・Flow" || dynamicRow.GetDisplayName(en)!="Pump!Flow")
    throw new InvalidOperationException("Dynamic localized flatten failed.");
Console.WriteLine("Independent v3 consumer passed.");

[GenerateInspection, GenerateFieldCatalog("model", TypedFields = true)]
public sealed partial record Model([property:FieldId("fixed")] int Id, IReadOnlyList<Peak> Peaks, IReadOnlyDictionary<string,int> Map);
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
