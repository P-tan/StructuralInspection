using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed class CatalogHierarchyRoot
{
    public CatalogHierarchyPump? Pump=>throw new InvalidOperationException("Unselected getter.");
    public IReadOnlyDictionary<string,CatalogHierarchyPump> Pumps=>throw new InvalidOperationException("Unselected getter.");
    public IReadOnlyList<CatalogHierarchyRow> Rows=>throw new InvalidOperationException("Unselected getter.");
}
public sealed record CatalogHierarchyPump(double Flow);
public sealed record CatalogHierarchyRow([property:InspectionKey]string Id,double Area);

public sealed class V4CatalogGroupMetadataTests
{
    private static CatalogPlan<CatalogHierarchyRoot> Create(bool reflection)
    {
        if(reflection)return ReflectionInspection.CreateCatalogPlan<CatalogHierarchyRoot>();
        var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
        var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
            f=>f.FieldType==typeof(GeneratedSchema<CatalogHierarchyRoot>));
        return Assert.IsType<GeneratedSchema<CatalogHierarchyRoot>>(descriptor.GetValue(null)).CreateCatalogPlan();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Groups_and_repeats_are_static_and_retain_declared_element_contracts(bool reflection)
    {
        var catalog=Create(reflection);
        var groups=catalog.Groups.ToDictionary(g=>g.Id,StringComparer.Ordinal);
        Assert.Equal(CatalogKind.Object,groups["auto:"].Kind);
        Assert.Equal(typeof(CatalogHierarchyPump),groups["auto:m:Pump"].Type);
        Assert.Equal(CatalogKind.Object,groups["auto:m:Pump"].Kind);
        Assert.Equal("Pump",Assert.Single(groups["auto:m:Pump"].Steps).Member);
        var map=groups["auto:m:Pumps"];
        Assert.Equal(CatalogKind.Map,map.Kind);
        Assert.Equal(typeof(string),map.KeyType);
        Assert.Equal(typeof(CatalogHierarchyPump),map.ElementType);
        var element=groups["auto:m:Pumps/e"];
        Assert.Equal(CatalogKind.Object,element.Kind);
        Assert.Equal(map.Id,element.Steps[^1].Scope);
        var rows=groups["auto:m:Rows"];
        Assert.Equal(CatalogKind.KeyedSequence,rows.Kind);
        Assert.Equal(typeof(string),rows.KeyType);
        Assert.Equal(typeof(CatalogHierarchyRow),rows.ElementType);
        Assert.DoesNotContain(catalog.Fields,f=>groups.ContainsKey(f.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mapping_and_composition_preserve_group_ids_and_qualify_repeat_scopes(bool reflection)
    {
        var original=Create(reflection);
        var mapped=original.MapSource<int>(_=>throw new InvalidOperationException("Must not map."));
        Assert.Equal(original.Groups.Select(g=>g.Id),mapped.Groups.Select(g=>g.Id));
        var combined=CatalogPlan<int>.Compose(("a",mapped),("b",mapped));
        string Id(string catalog,string field)=>CatalogPlan<int>.Qualify(new FieldReference(new(catalog), new(field)));
        var groups=combined.Groups.ToDictionary(g=>g.Id,StringComparer.Ordinal);
        Assert.Equal(original.Groups.Count*2,groups.Count);
        foreach(var ns in new[]{"a","b"})
        {
            var group=groups[Id(ns,"auto:m:Rows/e")];
            Assert.Equal(Id(ns,"auto:m:Rows"),group.Steps[^1].Scope);
            Assert.Equal("catalog:"+ns,group.Steps[0].Member);
            Assert.Equal(typeof(CatalogHierarchyRow),group.Type);
            Assert.Equal(typeof(CatalogHierarchyRow),groups[Id(ns,"auto:m:Rows")].ElementType);
        }
        Assert.Equal(original.Groups.Count,mapped.Groups.Count);
    }

    [Fact]
    public void Empty_object_and_repeat_are_not_lost_when_no_leaf_can_be_selected()
    {
        var element=new CatalogShape(typeof(CatalogHierarchyPump),CatalogKind.Object,[]);
        var shape=new CatalogShape(typeof(CatalogHierarchyRoot),CatalogKind.Object,
            [new CatalogMember(new PathSegment.Member("Empty"),()=>element),
             new CatalogMember(new PathSegment.Member("Rows"),()=>
                new CatalogShape(typeof(IReadOnlyList<CatalogHierarchyPump>),CatalogKind.Sequence,null,null,()=>element))]);
        var catalog=new CatalogPlan<CatalogHierarchyRoot>(shape,_=>throw new InvalidOperationException("Must not inspect."));
        Assert.Empty(catalog.Fields);
        var groups=catalog.Groups.ToDictionary(g=>g.Id,StringComparer.Ordinal);
        Assert.Equal(4,groups.Count);
        Assert.Equal(CatalogKind.Object,groups["auto:m:Empty"].Kind);
        Assert.Equal(CatalogKind.Sequence,groups["auto:m:Rows"].Kind);
        Assert.Equal(typeof(CatalogHierarchyPump),groups["auto:m:Rows"].ElementType);
        Assert.Equal("auto:m:Rows",groups["auto:m:Rows/e"].Steps[^1].Scope);
    }
}
