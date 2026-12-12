using System.Globalization;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record NestedScopeRoot(
    [property:PresentationFormatter(typeof(KeyFormatter),Target=PresentationFormatTarget.Key)]
    IReadOnlyDictionary<int,IReadOnlyDictionary<string,int>> Values);

public class AuditBase
{
    public int Id { get; init; }
}
public sealed class AuditDerived : AuditBase
{
    public int Value { get; init; }
}
[GenerateInspection]
public sealed record InheritedAuditRoot(IReadOnlyList<AuditDerived> Items);

public sealed class ReleaseAuditRegressionTests
{
    [Fact]
    public void Outer_key_formatter_does_not_leak_into_nested_map()
    {
        var a=new NestedScopeRoot(new Dictionary<int,IReadOnlyDictionary<string,int>>
        {
            [1]=new Dictionary<string,int>{{"inner",10}}
        });
        var b=new NestedScopeRoot(new Dictionary<int,IReadOnlyDictionary<string,int>>
        {
            [1]=new Dictionary<string,int>{{"inner",20}}
        });
        var culture=CultureInfo.InvariantCulture;
        var before=a.Inspect();
        var after=b.Inspect();
        var reflected=ReflectionInspection.Inspect(a);
        Assert.Equal(before,reflected);
        var expected=Assert.Single(a.CompareStructure(b).Changes);
        foreach(var change in new[]{expected,Assert.Single(ReflectionInspection.CompareStructure(a,b).Changes),Assert.Single(before.CompareStructure(after).Changes)})
        {
            Assert.Equal(expected,change);
            Assert.Equal(new[]{"Values","#1","inner"},change.Path.ToArray().Select(s=>s.RenderLabel(culture)));
        }
    }

    [Fact]
    public void Inherited_member_selector_uses_declared_slot_for_projection_and_identity()
    {
        var a=new InheritedAuditRoot([new AuditDerived{Id=1,Value=10},new AuditDerived{Id=2,Value=20}]);
        var b=new InheritedAuditRoot([new AuditDerived{Id=2,Value=21},new AuditDerived{Id=1,Value=10}]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<AuditDerived>().Member(x=>x.Id).Ignore();
        builder.For<AuditDerived>().Key(x=>x.Id);
        var options=builder.Build();
        var expected=a.CompareStructure(b,options).Changes.ToArray();
        Assert.Collection(expected,c=>Assert.IsType<Modified>(c),c=>Assert.IsType<Reordered>(c));
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        Assert.Equal(before,ReflectionInspection.Inspect(a,options));
        Assert.Equal(after,ReflectionInspection.Inspect(b,options));
        Assert.Equal(expected,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(expected,before.CompareStructure(after).Changes.ToArray());
    }
}
