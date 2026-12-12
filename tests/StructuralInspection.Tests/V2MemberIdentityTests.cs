using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record V2MemberIdentitySample(int Zeta,
    [property: InspectionId("stable")] int Renamed, int Alpha);

public sealed class V2MemberIdentityTests
{
    [Fact]
    public void Generated_member_identity_is_local_and_metadata_is_nonsemantic()
    {
        var value = new V2MemberIdentitySample(1,2,3);
        var group = Assert.IsType<Group>(value.Inspect());
        Assert.Equal(new[]{"Zeta","stable","Alpha"},
            group.Children.Select(x=>Assert.IsType<Member>(x.Segment).Id));
        var member = Assert.IsType<Member>(group.Children[1].Segment);
        Assert.Equal("Renamed",member.OriginalName);
        Assert.Equal(typeof(V2MemberIdentitySample),member.DeclaringType);
        Assert.Equal("Renamed",member.RenderLabel());
        Assert.Equal(new Member("stable"),member);
        Assert.Equal(new Member("stable").GetHashCode(),member.GetHashCode());
        var other = new Member("stable","Other",typeof(string));
        Assert.Equal(member,other);
    }

    [Fact]
    public void Direct_and_projected_diff_visit_object_members_in_ordinal_identity_order()
    {
        var before = new V2MemberIdentitySample(1,2,3);
        var after = new V2MemberIdentitySample(4,5,6);
        var direct = before.CompareStructure(after).Changes.ToArray();
        Assert.Equal(new[]{"Alpha","Zeta","stable"},
            direct.Select(x=>Assert.IsType<Member>(x.Path.LastSegment!).Id));
        Assert.Equal(direct,before.Inspect().CompareStructure(after.Inspect()).Changes.ToArray());
    }
}
