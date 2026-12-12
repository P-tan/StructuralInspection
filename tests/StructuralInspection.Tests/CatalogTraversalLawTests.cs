using System.ComponentModel.DataAnnotations;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateFieldCatalog("navigation")]
public sealed partial class NavigationSource
{
    [FieldId("Left")] public NavigationBranch Left => throw new InvalidOperationException();
    [FieldId("Right")] public NavigationBranch Right => throw new InvalidOperationException();
    [FieldId("Rows")] public IReadOnlyList<NavigationBranch> Rows => throw new InvalidOperationException();
    [FieldId("auto:m:unrelated/e"), Display(Name = "Amount")] public int Total => throw new InvalidOperationException();
}

public sealed class NavigationBranch
{
    [InspectionId("a/µ"), Display(Name = "Amount")] public int Amount => throw new InvalidOperationException();
}

// Recursion forces the shared graph even below the small schema threshold.
// The wide root uses indexed lookup, its children use the short linear scan.
[GenerateFieldCatalog("dispatch")]
public sealed partial record Dispatch(
    IReadOnlyList<NavigationBranch> Incoming, IReadOnlyList<NavigationBranch> Outgoing,
    int A, int B, int C, int D, int E, int F, RecursiveTreeItem Payload);

public sealed class CatalogTraversalLawTests
{
    private sealed record Entry(FieldReference Reference, FieldReference? Parent, FieldKind Kind, int Depth);

    // The oracle is a preorder list constructed solely from the input model.
    // In particular it never walks the catalog or splits an ID to infer a parent.
    private static void Verify<T>(FieldCatalog<T> catalog, List<Entry> expected, int depth, bool recursive)
    {
        Assert.Equal(recursive, catalog.IsRecursive);
        static (FieldReference, FieldReference?, FieldKind) Actual(FieldDefinition field)
            => (field.Reference, field.Parent, field.Kind);
        static (FieldReference, FieldReference?, FieldKind) Wanted(Entry entry)
            => (entry.Reference, entry.Parent, entry.Kind);

        for (int limit = 0; limit <= depth; limit++)
            Assert.Equal(expected.Where(e => e.Depth <= limit).Select(Wanted),
                catalog.GetDescendants(maxDepth: limit).Select(Actual));
        if (!recursive) Assert.Equal(expected.Select(Wanted), catalog.GetDescendants().Select(Actual));

        var seen = new HashSet<FieldReference>();
        foreach (var item in catalog.GetDescendants(maxDepth: depth))
            Assert.True(seen.Add(item.Reference), item.Reference.FieldId.Value);
        AssertChildren(null);
        var parents = expected.ToDictionary(e => e.Reference, e => e.Parent);
        for (int i = 0; i < expected.Count; i++)
        {
            var entry = expected[i];
            Assert.True(catalog.TryGetField(entry.Reference, out var field));
            Assert.Equal(Wanted(entry), Actual(field));
            Assert.Equal(entry.Parent, catalog.GetParent(entry.Reference)?.Reference);
            var ancestors = new List<FieldReference>();
            for (var parent = entry.Parent; parent is not null; parent = parents[parent])
                ancestors.Add(parent);
            Assert.Equal(ancestors, catalog.GetAncestors(entry.Reference).Select(f => f.Reference));
            if (entry.Depth < depth) AssertChildren(entry.Reference);

            var subtree = expected.Skip(i + 1).TakeWhile(e => e.Depth > entry.Depth).ToArray();
            for (int relative = 0; relative <= depth - entry.Depth; relative++)
                Assert.Equal(subtree.Where(e => e.Depth <= entry.Depth + relative).Select(Wanted),
                    catalog.GetDescendants(entry.Reference, relative).Select(Actual));
            if (!recursive || entry.Kind == FieldKind.Scalar)
                Assert.Equal(subtree.Select(Wanted), catalog.GetDescendants(entry.Reference).Select(Actual));
        }

        void AssertChildren(FieldReference? parent)
            => Assert.Equal(expected.Where(e => e.Parent == parent).Select(Wanted),
                catalog.GetChildren(parent).Select(Actual));
    }

    [Fact]
    public void Every_subset_of_shared_groups_a_repeat_and_a_pinned_leaf_has_the_same_navigation_in_all_three_modes()
    {
        var id = new CatalogId("navigation");
        FieldReference Ref(string field) => new(id, new(field));
        const string total = "auto:m:unrelated/e";
        const string amount = "/m:a%2F%C2%B5";

        for (int mask = 0; mask < 16; mask++)
        {
            var options = InspectionConfiguration.CreateBuilder();
            var source = options.For<NavigationSource>();
            var expected = new List<Entry>();
            if ((mask & 1) == 0) source.Member(x => x.Left).Ignore();
            else AddGroup("Left");
            if ((mask & 2) == 0) source.Member(x => x.Right).Ignore();
            else AddGroup("Right");
            if ((mask & 4) == 0) source.Member(x => x.Rows).Ignore();
            else
            {
                expected.Add(new(Ref("Rows"), null, FieldKind.Repeated, 1));
                expected.Add(new(Ref("auto:m:Rows/e"), Ref("Rows"), FieldKind.Group, 2));
                expected.Add(new(Ref("auto:m:Rows/e" + amount), Ref("auto:m:Rows/e"), FieldKind.Scalar, 3));
            }
            if ((mask & 8) == 0) source.Member(x => x.Total).Ignore();
            else expected.Add(new(Ref(total), null, FieldKind.Scalar, 1));

            var configuration = options.Build();
            Verify(NavigationSource.CreateFieldCatalog(configuration), expected, 4, false);
            Verify(ReflectionInspection.CreateFieldCatalog<NavigationSource>(id, configuration), expected, 4, false);
            var dynamicView = FieldCatalog<NavigationSource>.Define(id, fields =>
            {
                if ((mask & 8) != 0) fields.Field(new(total), x => x.Total, _ => throw new InvalidOperationException());
                if ((mask & 4) != 0) fields.Repeat(new("Rows"), x => x.Rows, row => AddAmount(row, "Rows/e"));
                if ((mask & 2) != 0) fields.Group(new("Right"), x => x.Right, row => AddAmount(row, "Right"));
                if ((mask & 1) != 0) fields.Group(new("Left"), x => x.Left, row => AddAmount(row, "Left"));
            });
            Verify(dynamicView, expected, 4, false);

            void AddGroup(string group)
            {
                expected.Add(new(Ref(group), null, FieldKind.Group, 1));
                expected.Add(new(Ref("auto:m:" + group + amount), Ref(group), FieldKind.Scalar, 2));
            }
            static void AddAmount(FieldBuilder<NavigationBranch> branch, string group)
                => branch.Field(new("auto:m:" + group + amount), row => row.Amount, _ => throw new InvalidOperationException());
        }
    }

    [Fact]
    public void Unknown_references_fail_at_the_call_site_even_when_the_depth_is_zero()
    {
        var catalog = NavigationSource.CreateFieldCatalog();
        foreach (var item in new[] { new FieldReference(catalog.Id, new("missing")),
                                      new FieldReference(new("other"), new("Rows")) })
        {
            Assert.Throws<ArgumentException>(() => catalog.GetParent(item));
            Assert.Throws<ArgumentException>(() => catalog.GetAncestors(item));
            Assert.Throws<ArgumentException>(() => catalog.GetChildren(item));
            Assert.Throws<ArgumentException>(() => catalog.GetDescendants(item, 0));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Depth_is_required_only_if_the_start_can_reach_recursion_including_through_a_view(bool reflection)
    {
        var shipment = reflection
            ? ReflectionInspection.CreateFieldCatalog<RecursiveShipment>(new("shipment"))
            : RecursiveShipment.CreateFieldCatalog();
        var details = new FieldReference(shipment.Id, new("auto:m:Details"));
        var root = new FieldReference(shipment.Id, new("auto:m:Root"));
        Assert.True(shipment.IsRecursive);
        Assert.Single(shipment.GetDescendants(details));
        Assert.Throws<InvalidOperationException>(() => shipment.GetDescendants(root));
        Assert.Empty(shipment.GetDescendants(root, 0));

        var source = NavigationSource.CreateFieldCatalog();
        var scope = new FieldReference(source.Id, new("Rows"));
        var element = Assert.Single(source.GetChildren(scope)).Reference;
        var sibling = new FieldReference(source.Id, new("Left"));
        var joined = source.Extend(scope, shipment, (NavigationBranch _) => throw new InvalidOperationException());
        Assert.True(joined.IsRecursive);
        Assert.Single(joined.GetDescendants(sibling));
        Assert.Single(joined.GetDescendants(details));
        Assert.Throws<InvalidOperationException>(() => joined.GetDescendants());
        Assert.Throws<InvalidOperationException>(() => joined.GetDescendants(scope));
        Assert.Throws<InvalidOperationException>(() => joined.GetDescendants(element));
        Assert.Throws<InvalidOperationException>(() => joined.GetDescendants(root));
        var city = Assert.Single(joined.GetDescendants(details));
        Assert.Equal(new[] { details, element, scope }, joined.GetAncestors(city.Reference).Select(f => f.Reference));
        Assert.Equal(element, joined.GetParent(details)!.Reference);
        Assert.Null(joined.GetParent(scope));
        Assert.Empty(joined.GetAncestors(scope));
    }

    [Fact]
    public void A_recursive_view_only_affects_the_mounted_list_even_after_mapping_and_configuration()
    {
        var source = Dispatch.CreateFieldCatalog();
        var incoming = new FieldReference(source.Id, new("auto:m:Incoming"));
        var outgoing = new FieldReference(source.Id, new("auto:m:Outgoing"));
        var shipment = RecursiveShipment.CreateFieldCatalog();
        var batch = new FieldReference(shipment.Id, new("batch"));
        var joined = source.Extend(incoming, shipment, (NavigationBranch _) => throw new InvalidOperationException())
            .MapSource<int>(_ => throw new InvalidOperationException())
            .WithComparer(batch, StringComparer.OrdinalIgnoreCase);

        Assert.Throws<InvalidOperationException>(() => joined.GetDescendants(incoming));
        Assert.Equal([FieldKind.Group, FieldKind.Scalar], joined.GetDescendants(outgoing).Select(f => f.Kind));
        Assert.Equal(incoming, joined.GetAncestors(batch).Last().Reference);
        Assert.Equal(batch, joined.GetDescendants(incoming, 2).Single(f => f.Reference == batch).Reference);
        Assert.False(joined.TryGetField(new(source.Id, new("auto:m:incoming")), out _));
    }

    [Fact]
    public void Recursive_map_emits_keys_before_values_and_resumes_each_ancestor_at_the_right_sibling()
    {
        var id = new CatalogId("folders");
        FieldReference Ref(string field) => new(id, new(field));
        var expected = new List<Entry>();
        const int limit = 10;
        var sizes = new List<Entry>();
        string path = "auto:";
        FieldReference? parent = null;
        for (int depth = 1; depth < limit; depth += 2)
        {
            var map = Ref(path + "m:Folders");
            var value = Ref(path + "m:Folders/e");
            expected.Add(new(map, parent, FieldKind.Repeated, depth));
            expected.Add(new(Ref(path + "m:Folders/k"), map, FieldKind.Scalar, depth + 1));
            expected.Add(new(value, map, FieldKind.Group, depth + 1));
            sizes.Add(new(Ref(path + "m:Size"), parent, FieldKind.Scalar, depth));
            path += "m:Folders/e/";
            parent = value;
        }
        sizes.Reverse();
        expected.AddRange(sizes);
        var generated = RecursiveFolder.CreateFieldCatalog();
        var reflection = ReflectionInspection.CreateFieldCatalog<RecursiveFolder>(id);
        Verify(generated, expected, limit, true);
        Verify(reflection, expected, limit, true);

        // The same local ID belongs to a different catalog, at one occurrence only.
        var extra = new FieldReference(new("summary"), new("auto:m:Size"));
        var summary = FieldCatalog<int>.Define(extra.CatalogId, root =>
            root.Field<int>(extra.FieldId, _ => throw new InvalidOperationException()));
        var scope = Ref("auto:m:Folders");
        expected.Insert(expected.Count - 1, new(extra, Ref("auto:m:Folders/e"), FieldKind.Scalar, 3));
        foreach (var catalog in new[] { generated, reflection })
        {
            var combined = catalog.Extend(scope, summary, (RecursiveFolder _) => throw new InvalidOperationException());
            Verify(combined, expected, limit, true);
            var plan = combined.Prepare(new FieldSelection(extra, ElementSelector.All(scope)));
            Assert.Equal(extra, Assert.Single(plan.Export().Selections).Reference);
        }
    }
}
