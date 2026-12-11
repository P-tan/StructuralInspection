using System.Numerics;
using System.Reflection;
using StructuralInspection.Generated;
using Xunit;

namespace StructuralInspection.Tests;

public enum CatalogNumericProbeEnum : int { One=1 }

[GenerateInspection]
public sealed class CatalogNumericProbe
{
    public double Signal => throw new InvalidOperationException("Getter must not be evaluated.");
    public int? Count => throw new InvalidOperationException("Getter must not be evaluated.");
    public CatalogNumericProbeEnum Category => throw new InvalidOperationException("Getter must not be evaluated.");
    public string Name => throw new InvalidOperationException("Getter must not be evaluated.");
    public Complex Spectrum => throw new InvalidOperationException("Getter must not be evaluated.");
}

public sealed class V4CatalogNumericMetadataTests
{
    [Theory]
    [InlineData(typeof(sbyte),true)]
    [InlineData(typeof(byte),true)]
    [InlineData(typeof(short),true)]
    [InlineData(typeof(ushort),true)]
    [InlineData(typeof(int),true)]
    [InlineData(typeof(uint),true)]
    [InlineData(typeof(long),true)]
    [InlineData(typeof(ulong),true)]
    [InlineData(typeof(nint),true)]
    [InlineData(typeof(nuint),true)]
    [InlineData(typeof(Int128),true)]
    [InlineData(typeof(UInt128),true)]
    [InlineData(typeof(Half),true)]
    [InlineData(typeof(float),true)]
    [InlineData(typeof(double),true)]
    [InlineData(typeof(decimal),true)]
    [InlineData(typeof(BigInteger),true)]
    [InlineData(typeof(Complex),true)]
    [InlineData(typeof(double?),true)]
    [InlineData(typeof(int?),true)]
    [InlineData(typeof(Complex?),true)]
    [InlineData(typeof(bool),false)]
    [InlineData(typeof(char),false)]
    [InlineData(typeof(string),false)]
    [InlineData(typeof(DateTime),false)]
    [InlineData(typeof(TimeSpan),false)]
    [InlineData(typeof(Guid),false)]
    [InlineData(typeof(CatalogNumericProbeEnum),false)]
    [InlineData(typeof(CatalogNumericProbeEnum?),false)]
    [InlineData(typeof(object),false)]
    public void Numeric_category_does_not_infer_from_convertibility_or_enum_storage(Type type,bool numeric)
        => Assert.Equal(numeric,CatalogNumericType.IsNumeric(type));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Effective_catalog_identifies_numeric_fields_without_a_source_instance(bool reflection)
    {
        CatalogPlan<CatalogNumericProbe> catalog;
        if(reflection) catalog=ReflectionInspection.CreateCatalogPlan<CatalogNumericProbe>();
        else
        {
            var storage=typeof(GeneratedInspectionExtensions).GetNestedType("ConfiguredSchemas",BindingFlags.NonPublic)!;
            var descriptor=Assert.Single(storage.GetFields(BindingFlags.Static|BindingFlags.NonPublic),
                f=>f.FieldType==typeof(GeneratedSchema<CatalogNumericProbe>));
            catalog=Assert.IsType<GeneratedSchema<CatalogNumericProbe>>(descriptor.GetValue(null)).CreateCatalogPlan();
        }
        var definitions=catalog.Fields.ToDictionary(f=>f.Id,StringComparer.Ordinal);
        Assert.Equal(5,definitions.Count);
        Assert.True(definitions["auto:m:Signal"].IsNumeric);
        Assert.True(definitions["auto:m:Count"].IsNumeric);
        Assert.True(definitions["auto:m:Spectrum"].IsNumeric);
        Assert.False(definitions["auto:m:Category"].IsNumeric);
        Assert.False(definitions["auto:m:Name"].IsNumeric);
        Assert.Equal(typeof(int?),definitions["auto:m:Count"].Type);
    }
}
