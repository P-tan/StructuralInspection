using System.Collections.Immutable;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection, GenerateFieldCatalog("map-policy")]
public sealed partial record MapPolicyModel(IReadOnlyDictionary<string, string> Values);

public sealed class LogicalMapPolicyTests
{
    private static MapPolicyModel Model(IEqualityComparer<string> policy, string value, StringComparer? keys = null)
        => new(ImmutableDictionary.Create<string, string>(keys ?? StringComparer.Ordinal, policy).Add("id", value));

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Selection_uses_only_effective_value_policy_and_preserves_key_identity(bool reflection, bool sparse)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<MapPolicyModel>(new("map-policy"))
            : MapPolicyModel.CreateFieldCatalog();
        FieldReference Field(string suffix) => new(catalog.Id, new("auto:m:Values" + suffix));
        var binding = sparse ? ElementSelector.ByKey(Field(""), "id") : ElementSelector.All(Field(""));
        var key = new FieldSelection(Field("/k"), binding);
        var value = new FieldSelection(Field("/e"), binding);
        var before = Model(StringComparer.Ordinal, "A");
        var same = Model(StringComparer.OrdinalIgnoreCase, "A");
        var changed = Model(StringComparer.OrdinalIgnoreCase, "B");
        var domain = reflection ? ReflectionInspection.CompareStructure(before, same) : before.CompareStructure(same);
        Assert.Equal(CollectionPolicyChange.ValueEquality,
            Assert.IsType<Change.Modified>(Assert.Single(domain.Changes)).PolicyChanges);
        Assert.True(catalog.Prepare(value).CompareStructure(before, same).HasChanges);
        Assert.False(catalog.Prepare(key).CompareStructure(before, changed).HasChanges);
        Assert.False(catalog.Prepare(key).CompareStructure(Model(EqualityComparer<string>.Default, "A"), changed).HasChanges);
        var empty = new MapPolicyModel(ImmutableDictionary<string, string>.Empty);
        var custom = new MapPolicyModel(ImmutableDictionary.Create<string, string>(
            EqualityComparer<string>.Default, StringComparer.OrdinalIgnoreCase));
        Assert.False(catalog.Prepare(key).CompareStructure(empty, custom).HasChanges);
        var filter = ElementSelector.Where<string>(Field(""), Field("/e"), text => text == "A");
        var filtered = catalog.Prepare(new FieldSelection(Field("/k"), filter));
        Assert.False(filtered.CompareStructure(before, changed).HasChanges);
        var defaults = catalog.WithComparer(Field("/e"), EqualityComparer<string>.Default);
        Assert.False(defaults.Prepare(value).CompareStructure(before, same).HasChanges);
        Assert.True(defaults.Prepare(value).CompareStructure(same, Model(StringComparer.OrdinalIgnoreCase, "a")).HasChanges);
        var overridden = catalog.WithComparer(Field("/e"), StringComparer.OrdinalIgnoreCase);
        foreach (var view in new[] { overridden.Prepare(value), overridden.Prepare(key, value) })
        {
            Assert.False(view.CompareStructure(before, same).HasChanges);
            Assert.False(view.CompareStructure(before, Model(StringComparer.OrdinalIgnoreCase, "a")).HasChanges);
            var change = Assert.IsType<Change.Modified>(Assert.Single(view.CompareStructure(before, changed).Changes));
            Assert.Equal("id", Assert.IsType<PathSegment.Key>(change.Path.LastSegment).Value);
            Assert.Equal("B", Assert.IsType<InspectionNode.Scalar>(change.After).Value);
            Assert.Equal(CollectionPolicyChange.KeyEquality,
                Assert.IsType<Change.Modified>(Assert.Single(view.CompareStructure(before,
                    Model(StringComparer.OrdinalIgnoreCase, "A", StringComparer.OrdinalIgnoreCase)).Changes)).PolicyChanges);
        }
    }
}

[GenerateFieldCatalog("same-role-values")]
public sealed partial record MatchingRoleInput(IReadOnlyDictionary<int, int> Map);

public sealed class MapRoleTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ordered_map_key_selection_retains_order_and_requires_keyed_projection(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<MatchingRoleInput>(new("same-role-values"))
            : MatchingRoleInput.CreateFieldCatalog();
        var scope = new FieldReference(catalog.Id, new("auto:m:Map"));
        var selection = catalog.Prepare(new FieldSelection(new(catalog.Id, new("auto:m:Map/k")),
            ElementSelector.All(scope)));
        var left = new MatchingRoleInput(new OrderedDictionary<int, int> { [1] = 1, [2] = 2 });
        var right = new MatchingRoleInput(new OrderedDictionary<int, int> { [2] = 7, [1] = 4 });
        var comparison = selection.CompareStructure(left, right);
        Assert.IsType<Change.Reordered>(Assert.Single(comparison.Changes));
        var entries = ProjectionConfiguration.CreateBuilder();
        entries.For<MatchingRoleInput>().Member(x => x.Map).AsEntries();
        Assert.Throws<InvalidOperationException>(() => comparison.Project(entries.Build()));
        var list = ProjectionConfiguration.CreateBuilder();
        list.For<MatchingRoleInput>().Member(x => x.Map).AsList();
        Assert.Single(comparison.Project(list.Build()).Changes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Changing_selection_from_key_to_equal_value_preserves_both_roles(bool reflection)
    {
        var catalog = reflection
            ? ReflectionInspection.CreateFieldCatalog<MatchingRoleInput>(new("same-role-values"))
            : MatchingRoleInput.CreateFieldCatalog();
        var all = ElementSelector.All(new(catalog.Id, new("auto:m:Map")));
        var input = new MatchingRoleInput(new Dictionary<int, int> { [7] = 7 });
        InspectionNode Select(string id)
            => catalog.Prepare(new FieldSelection(new(catalog.Id, new(id)), all)).Inspect(input);
        var keys = Select("auto:m:Map/k");
        var values = Select("auto:m:Map/e");
        Assert.NotEqual(keys, values);
        foreach (var comparison in new[] { keys.CompareStructure(values), values.CompareStructure(keys) })
        {
            var change = Assert.IsType<Change.Modified>(Assert.Single(comparison.Changes));
            Assert.IsType<PathSegment.Key>(change.Path.LastSegment);
            Assert.False(catalog.TryGetField(change, out _));
        }
    }
}
