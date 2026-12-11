namespace StructuralInspection;

// A declared logical field can expose a basic value type different from
// its actual storage type. The contract is supplied by the schema owner;
// it is never inferred by evaluating a field or inspecting a runtime value.
internal sealed record CatalogVariantDescriptor
{
    internal Type StorageType {get;}
    internal Type BasicType {get;}
    internal CatalogValueContract Contract {get;}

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
