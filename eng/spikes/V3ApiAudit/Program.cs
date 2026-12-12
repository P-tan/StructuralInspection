using System.Globalization;
using System.Reflection;
using StructuralInspection;

// Audit the actual packaged assembly, not source declarations. Include
// compiler-generated record members and externally accessible protected members.
var assembly = typeof(InspectionNode).Assembly;
if (assembly.GetReferencedAssemblies().Any(reference =>
        string.Equals(reference.Name, "ValueCollections", StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("The packaged runtime must be independent of ValueCollections.");
var nullability = new NullabilityInfoContext();
var rows = new List<string>();
foreach (var type in assembly.GetExportedTypes())
{
    string name = TypeName(type);
    rows.Add($"type {name} {TypeKind(type)} base={TypeName(type.BaseType)} interfaces={string.Join(";",type.GetInterfaces().Select(TypeName).Order(StringComparer.Ordinal))} {Constraints(type.GetGenericArguments().Where(t=>t.IsGenericParameter))}");
    foreach (var member in type.GetMembers(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly))
    {
        switch (member)
        {
            case MethodInfo method when Visible(method):
                rows.Add($"{name} method {Access(method)} {method.Name}{Constraints(method.GetGenericArguments())} ({Parameters(method.GetParameters())}) -> {Annotated(nullability.Create(method.ReturnParameter))}");
                break;
            case ConstructorInfo ctor when Visible(ctor):
                rows.Add($"{name} constructor {Access(ctor)} ({Parameters(ctor.GetParameters())})");
                break;
            case PropertyInfo property when property.GetAccessors(true).Any(Visible):
                rows.Add($"{name} property {property.Name} ({Parameters(property.GetIndexParameters())}) : {Annotated(nullability.Create(property))} accessors={string.Join(";",property.GetAccessors(true).Where(Visible).Select(a=>a.Name+":"+Access(a)).Order(StringComparer.Ordinal))}");
                break;
            case FieldInfo field when field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly:
                rows.Add($"{name} field {field.Attributes} {field.Name} : {Annotated(nullability.Create(field))} {(field.IsLiteral?Constant(field.GetRawConstantValue()):"")}");
                break;
            case EventInfo e when e.AddMethod is { } add && Visible(add):
                rows.Add($"{name} event {e.Name} : {TypeName(e.EventHandlerType)} {Access(add)}");
                break;
        }
    }
}
foreach (var row in rows.Order(StringComparer.Ordinal))
    Console.WriteLine(row.TrimEnd());

static bool Visible(MethodBase method) => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;
static string Access(MethodBase m) => $"{(m.IsPublic?"public":m.IsFamily?"protected":"protected internal")} {(m.IsStatic?"static":"instance")} {(m.IsAbstract?"abstract":m.IsVirtual?"virtual":"")} {(m.IsFinal?"final":"")}";
static string TypeKind(Type t) => t.IsEnum?"enum":t.IsInterface?"interface":t.IsValueType?"struct":t.IsAbstract&&t.IsSealed?"static class":t.IsAbstract?"abstract class":t.IsSealed?"sealed class":"class";
static string TypeName(Type? t)
{
    if(t is null)return "-";
    if(t.IsGenericParameter)return t.Name;
    if(t.IsByRef)return TypeName(t.GetElementType())+"&";
    if(t.IsArray)return TypeName(t.GetElementType())+"["+new string(',',t.GetArrayRank()-1)+"]";
    if(t.IsGenericType)return t.GetGenericTypeDefinition().FullName+"<"+string.Join(",",t.GetGenericArguments().Select(TypeName))+">";
    return t.FullName??t.Name;
}
static string Annotated(NullabilityInfo n)
{
    string state=$"[{n.ReadState}/{n.WriteState}]";
    if(n.ElementType is { } item)state+="{"+Annotated(item)+"}";
    if(n.GenericTypeArguments.Length!=0)state+="<"+string.Join(",",n.GenericTypeArguments.Select(Annotated))+">";
    return TypeName(n.Type)+state;
}
static string Constraints(IEnumerable<Type> args)=>string.Join(";",args.Select(t=>t.Name+":"+t.GenericParameterAttributes+":"+string.Join(",",t.GetGenericParameterConstraints().Select(TypeName).Order(StringComparer.Ordinal))));
static string Constant(object? value)=>value is null?"null":value is string s?System.Text.Json.JsonSerializer.Serialize(s):Convert.ToString(value,CultureInfo.InvariantCulture)??"";
string Parameters(ParameterInfo[] parameters)=>string.Join(", ",parameters.Select(p=>$"{p.Attributes} {p.Name}:{Annotated(nullability.Create(p))}{(p.HasDefaultValue?"="+Constant(p.DefaultValue):"")}"));
