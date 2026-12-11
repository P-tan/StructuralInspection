using System.Globalization;

namespace StructuralInspection;

// #193 experiment: explicit typed storage adapter. The static contract is
// available without constructing a storage value or inferring its runtime type.
internal sealed record CatalogVariantDescriptor(Type StorageType,Type BasicType,CatalogValueContract Contract);

internal sealed class CatalogVariantAdapter<TStorage,TBasic>
{
    private readonly Func<TStorage,(bool IsValue,TBasic Value)> extract;
    internal CatalogVariantDescriptor Descriptor {get;}

    internal CatalogVariantAdapter(CatalogValueContract contract,Func<TStorage,(bool IsValue,TBasic Value)> extract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(extract);
        Descriptor=new(typeof(TStorage),typeof(TBasic),contract);
        this.extract=extract;
    }

    // Existing presentation configuration continues to accept the declared
    // storage type. The numeric callback sees only a typed basic value.
    internal Func<TStorage,CultureInfo,string?> BindFormatter(
        Func<TBasic,CultureInfo,string?> basic,Func<TStorage,CultureInfo,string?> other)
    {
        ArgumentNullException.ThrowIfNull(basic);
        ArgumentNullException.ThrowIfNull(other);
        return (storage,culture)=>
        {
            var result=extract(storage);
            return result.IsValue
                ? basic(result.Value,culture)??DisplayFormatting.Format(result.Value,culture)
                : other(storage,culture);
        };
    }
}
