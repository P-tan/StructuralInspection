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
                catalog.EnumerateFields(limit).Select(Actual));
        if (!recursive) Assert.Equal(expected.Select(Wanted), catalog.EnumerateFields().Select(Actual));

        var seen = new HashSet<FieldReference>();
        foreach (var item in catalog.EnumerateFields(depth))
            Assert.True(seen.Add(item.Reference), item.Reference.FieldId.Value);
        AssertChildren(null);
        foreach (var entry in expected)
        {
            Assert.True(catalog.TryGetField(entry.Reference, out var field));
            Assert.Equal(Wanted(entry), Actual(field));
            if (entry.Depth < depth) AssertChildren(entry.Reference);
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
