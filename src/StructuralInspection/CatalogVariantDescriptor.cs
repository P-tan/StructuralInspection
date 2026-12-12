namespace StructuralInspection;

// A declared logical field can expose a basic value type different from
// its actual storage type. The contract is supplied by the schema owner;
// it is never inferred by evaluating a field or inspecting a runtime value.
internal sealed record CatalogVariantDescriptor
{
    internal Type StorageType {get;}
    internal Type BasicType {get;}
    internal CatalogValueContract? Contract {get;}
    private Delegate? Extract {get;}

    // A runtime extractor does not declare a persistent semantic contract.
    private CatalogVariantDescriptor(Type storageType, Type basicType, Delegate extract)
    {
        StorageType = storageType;
        BasicType = basicType;
        Extract = extract;
    }

    internal static CatalogVariantDescriptor Runtime<TStorage, TBasic>(
        Func<TStorage, (bool IsValue, TBasic Value)> extract)
        => new(typeof(TStorage), typeof(TBasic), extract);

    internal Func<TStorage, (bool IsValue, TBasic Value)> Extractor<TStorage, TBasic>()
        => StorageType == typeof(TStorage) && BasicType == typeof(TBasic) &&
           Extract is Func<TStorage, (bool, TBasic)> extract
            ? extract : throw new ArgumentException("Variant extractor type mismatch.");

    private CatalogVariantDescriptor(Type storageType,Type basicType,CatalogValueContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if(contract.Nullable && basicType.IsValueType && Nullable.GetUnderlyingType(basicType) is null)
            throw new ArgumentException("The basic type cannot represent null.",nameof(contract));
        if(contract.StorageNullable && storageType.IsValueType && Nullable.GetUnderlyingType(storageType) is null)
            throw new ArgumentException("The storage type cannot represent null.",nameof(contract));
        StorageType=storageType;
        BasicType=basicType;
        Contract=contract;
    }

    internal static CatalogVariantDescriptor Create<TStorage,TBasic>(CatalogValueContract contract)
        =>new(typeof(TStorage),typeof(TBasic),contract);
}
