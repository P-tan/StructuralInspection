using ValueCollections;
using static StructuralInspection.InspectionNode;
using static StructuralInspection.Change;
using Member = StructuralInspection.PathSegment.Member;
using Element = StructuralInspection.PathSegment.Key;
using Index = StructuralInspection.PathSegment.Index;
using Xunit;

namespace StructuralInspection.Tests;

[GenerateInspection]
public sealed record ScalarFastPathRoot(IReadOnlyList<double> Numbers,IReadOnlyList<string?> Text);

public sealed class ScalarFastPathTests
{
    [Fact]
    public void Default_scalar_fast_path_preserves_null_nan_signed_zero_and_snapshots()
    {
        var a=new ScalarFastPathRoot([double.NaN,-0.0,1],[null,"abc","removed"]);
        var b=new ScalarFastPathRoot([double.NaN,0.0,2,3],[null,"ABC"]);
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ScalarFastPathRoot>().Member(x=>x.Numbers).Include();
        var options=builder.Build();
        var before=a.Inspect(options);
        var after=b.Inspect(options);
        var expected=a.CompareStructure(b).Changes.ToArray();
        Assert.Equal(4,expected.Length);
        Assert.Equal(expected,a.CompareStructure(b,options).Changes.ToArray());
        Assert.Equal(expected,ReflectionInspection.CompareStructure(a,b,options).Changes.ToArray());
        Assert.Equal(expected,before.CompareStructure(after).Changes.ToArray());
        Assert.Equal(a.Inspect(),before);
        Assert.Equal(b.Inspect(),after);
        Assert.Equal(before,ReflectionInspection.Inspect(a,options));
        Assert.Equal(after,ReflectionInspection.Inspect(b,options));
    }

    [Fact]
    public void Erased_sequence_uses_default_and_explicit_policy_is_preserved()
    {
        var a=new ScalarFastPathRoot([],new ValueArray<string?>([null,"abc"],StringComparer.OrdinalIgnoreCase));
        var b=new ScalarFastPathRoot([],new ValueArray<string?>([null,"ABC"],StringComparer.OrdinalIgnoreCase));
        var builder=InspectionConfiguration.CreateBuilder();
        builder.For<ScalarFastPathRoot>().Member(x=>x.Text).Include();
        var options=builder.Build();
        Assert.Single(a.CompareStructure(b,options).Changes);
        Assert.Single(ReflectionInspection.CompareStructure(a,b,options).Changes);
        Assert.NotEqual(a.Inspect(options),b.Inspect(options));

        builder.For<string?>().Equality(StringComparer.Ordinal,"ordinal-explicit");
        var explicitOptions=builder.Build();
        var expected=a.CompareStructure(b,explicitOptions).Changes.ToArray();
        Assert.IsType<Modified>(Assert.Single(expected));
        Assert.Equal(expected,ReflectionInspection.CompareStructure(a,b,explicitOptions).Changes.ToArray());
        Assert.Equal(expected,a.Inspect(explicitOptions).CompareStructure(b.Inspect(explicitOptions)).Changes.ToArray());
    }
}
