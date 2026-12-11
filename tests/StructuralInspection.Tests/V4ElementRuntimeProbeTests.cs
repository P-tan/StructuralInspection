using System.Collections.Immutable;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

// Real generated/reflection flat keyed-row plan: expose the original typed
// slot, retain the existing key index, and fall back to structural comparison
// for augmented rows. No public API and no generic collection support yet.
public sealed class V4ElementRuntimeProbeTests
{
    [GenerateInspection]
    public sealed record Model(IReadOnlyList<Row> Rows);
    public sealed class Row(string id,double area)
    {
        internal int KeyReads,AreaReads;
        [InspectionKey]
        public string Id {get {KeyReads++;return id;}}
        public double Area {get {AreaReads++;return area;}}
    }

    private static CatalogPlan<Model> Create(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<Model>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<Model>));
        return Assert.IsType<GeneratedSchema<Model>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Augmented_real_rows_share_keys_and_base_values_without_searching_source(bool reflection)
    {
        var plan=Create(reflection);
        var rows=new[]{new Row("a",2),new Row("b",3)};
        var rightRows=new[]{new Row("a",4),new Row("b",3)};
        var quality=new PathSegment.Member("quality");
        int maps=0;
        (InspectionNode.Group Original,InspectionNode.Group Augmented) Open(Row[] source)
        {
            var root=Assert.IsType<InspectionNode.Group>(plan.Open(new(source)).Root);
            var original=Assert.IsType<InspectionNode.Group>(Assert.Single(root.Children));
            var slots=Assert.IsAssignableFrom<IElementSlots<Row>>(original.TypedRows);
            var augmented=original.MapElementViews(i=>
            {
                var row=Assert.IsType<InspectionNode.Group>(original.Children[i]);
                var members=Enumerable.Range(0,row.Children.Count).Select(row.MemberIdentity).ToImmutableArray();
                return InspectionNode.Group.DeferredObject(row.Segment,members.Add(quality),j=>
                {
                    if(j<members.Length)return row.Children[j];
                    maps++;
                    // Mapper receives the original typed row (not a reconstruction).
                    return InspectionNode.Scalar.Create(quality,slots.GetElement(i).Area*2);
                },typeof(Row));
            });
            return (original,augmented);
        }
        var left=Open(rows);
        var right=Open(rightRows);
        Assert.All(rows.Concat(rightRows),row=>Assert.Equal(1,row.KeyReads));
        Assert.Equal(0,maps);
        Assert.Equal(0,rows.Sum(row=>row.AreaReads));
        var slot=left.Augmented.FindKey("a");
        Assert.Equal(0,slot);
        Assert.Same(left.Original.KeyIdentity(slot),left.Augmented.KeyIdentity(slot));
        var originalRow=Assert.IsType<InspectionNode.Group>(left.Original.Children[slot]);
        var augmentedRow=Assert.IsType<InspectionNode.Group>(left.Augmented.Children[slot]);
        int areaSlot=Enumerable.Range(0,originalRow.Children.Count).Single(i=>originalRow.MemberIdentity(i).Id=="Area");
        Assert.Same(originalRow.Children[areaSlot],augmentedRow.Children[areaSlot]);
        Assert.Equal(0,maps);
        Assert.Equal(4d,Assert.IsType<InspectionNode.Scalar>(augmentedRow.Children[^1]).Value);
        Assert.Equal(1,maps);
        Assert.Same(augmentedRow.Children[^1],augmentedRow.Children[^1]);
        Assert.Equal(1,maps);
        Assert.Null(left.Augmented.TypedRows);
        // The public comparison contract accepts root nodes only.
        InspectionNode.Group Root(InspectionNode.Group rows)=>new(PathSegment.Root.Instance,
            GroupKind.Object,[rows],declaredType:typeof(Model));
        var changes=Root(left.Augmented).Compare(Root(right.Augmented)).Changes.OfType<Change.Modified>().ToArray();
        Assert.Equal(2,changes.Length);
        Assert.Contains(changes,c=>c.Path.LastSegment is PathSegment.Member {Id:"quality"});
        Assert.All(rows.Concat(rightRows),row=>Assert.Equal(1,row.KeyReads));
        Assert.Equal(4,maps);
    }
}
