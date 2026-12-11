using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.CompilerServices;

namespace StructuralInspection;

// Reflection-only presentation metadata. Resource validation occurs when
// binding a plan; actual translations and formatter calls occur on display.
internal static class ReflectionPresentation
{
    internal static void ValidateTargets(MemberInfo? member,bool elements,bool keys)
    {
        if(member is null)return;
        foreach(var attribute in member.GetCustomAttributes<PresentationFormatterAttribute>())
        {
            bool supported=attribute.Target switch
            {
                PresentationFormatTarget.Value=>true,
                PresentationFormatTarget.Element=>elements,
                PresentationFormatTarget.Key=>keys,
                _=>false
            };
            if(!supported)
                throw new InvalidOperationException($"Formatter target {attribute.Target} is not available on {member.Name}.");
        }
    }

    internal static Func<object?,CultureInfo,string?>? Formatter(MemberInfo? member,PresentationFormatTarget target,Type valueType)
    {
        if(member is null)return null;
        var formatters=member.GetCustomAttributes<PresentationFormatterAttribute>().Where(a=>a.Target==target).ToArray();
        var display=target==PresentationFormatTarget.Value?member.GetCustomAttribute<DisplayFormatAttribute>():null;
        if(formatters.Length>1||formatters.Length==1&&display is not null)
            throw new InvalidOperationException($"Conflicting presentation rules on {member.Name}.");
        if(formatters.Length==1)
        {
            var type=formatters[0].FormatterType;
            if(type.IsAbstract||type.ContainsGenericParameters||
               !typeof(IPresentationFormatter<>).MakeGenericType(valueType).IsAssignableFrom(type))
                throw new InvalidOperationException($"Invalid formatter for {member.Name}.");
            return typeof(InspectionRuntime).GetMethod(nameof(InspectionRuntime.FormatValue))!
                .MakeGenericMethod(type,valueType).CreateDelegate<Func<object?,CultureInfo,string?>>();
        }
        if(display is null)return null;
        var composite=display.DataFormatString;
        var explicitNullText=member.CustomAttributes.Single(a=>a.AttributeType==typeof(DisplayFormatAttribute))
            .NamedArguments.Any(a=>a.MemberName==nameof(DisplayFormatAttribute.NullDisplayText));
        var nullText=explicitNullText?display.NullDisplayText:null;
        if(!string.IsNullOrEmpty(composite))
        {
            _=string.Format(CultureInfo.InvariantCulture,composite,new object());
            return (v,c)=>v is null?nullText:string.Format(c,composite,v);
        }
        return (v,_)=>v is null?nullText:null;
    }

    private static string ResourceTypeName(Type type)
    {
        var names = new Stack<string>();
        for (Type? t = type; t != null; t = t.DeclaringType)
            names.Push(t.Name.Split('`')[0]);
        return string.Join("_", names);
    }

    internal static Func<CultureInfo,string?>? Label(MemberInfo member)
    {
        var display=member.GetCustomAttribute<DisplayAttribute>(false);
        var explicitKey=member.GetCustomAttribute<PresentationResourceKeyAttribute>(false);
        var name=display?.Name;
        var resource=display?.ResourceType;
        if(explicitKey is not null&&(name is not null||resource is not null))
            throw new InvalidOperationException($"Conflicting Display and PresentationResourceKey on {member.Name}.");
        if(name is not null&&resource is null&&explicitKey is null)return _=>name;
        if(resource is null)
        {
            var declaring=member.DeclaringType!;
            var defaults=declaring.GetCustomAttribute<PresentationResourceAttribute>(false)
                ?? declaring.Assembly.GetCustomAttribute<PresentationResourceAttribute>();
            resource=explicitKey?.ResourceType??defaults?.ResourceType;
            if(explicitKey is not null)name=explicitKey.Key;
            else if(defaults is not null)
            {
                try { name=ResourceKeyPattern.Expand(defaults.KeyPattern,ResourceTypeName(declaring),member.Name,declaring.Namespace??""); }
                catch(ArgumentException ex) { throw new InvalidOperationException($"Invalid resource key pattern on {member.Name}.",ex); }
            }
            else return null;
        }
        if(resource is null||string.IsNullOrWhiteSpace(name)||resource.GetProperty(name,BindingFlags.Public|BindingFlags.Static)
            is not {PropertyType:var t,GetMethod:{IsPublic:true,IsStatic:true}}||t!=typeof(string))
            throw new InvalidOperationException($"Invalid display resource on {member.Name}.");
        return ResourceLookup(resource,name);
    }

    internal static Func<CultureInfo,string?>? FlattenSeparator(MemberInfo member,ProjectionFlattenAttribute? flatten)
    {
        if(flatten is null || (flatten.SeparatorResourceKey is null && flatten.SeparatorResourceType is null))return null;
        var declaring=member.DeclaringType!;
        var resource=flatten.SeparatorResourceType ??
            (declaring.GetCustomAttribute<PresentationResourceAttribute>(false) ??
             declaring.Assembly.GetCustomAttribute<PresentationResourceAttribute>())?.ResourceType;
        if(!flatten.ComposeName || string.IsNullOrWhiteSpace(flatten.SeparatorResourceKey) ||
            resource is null || resource.ContainsGenericParameters || resource.IsArray || resource.IsPointer || resource.IsByRef)
            throw new InvalidOperationException($"Invalid flatten separator resource on {member.Name}.");
        return ResourceLookup(resource,flatten.SeparatorResourceKey);
    }

    private static Func<CultureInfo,string?> ResourceLookup(Type resource,string name)
    {
        var property=resource.GetProperty("ResourceManager",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
        // Defer lookup to presentation. The resource provider owns translation
        // completeness and ResourceManager implements parent/neutral fallback.
        var manager=new Lazy<ResourceManager>(()=>
            (property?.PropertyType==typeof(ResourceManager)?(ResourceManager?)property.GetValue(null):null)
            ??new ResourceManager(resource));
        return culture=>manager.Value.GetString(name,culture);
    }

    private sealed record EnumLabels(Func<object?,CultureInfo,string?>? Format);
    private static readonly ConditionalWeakTable<Type,EnumLabels> enumLabels=new();
    internal static Func<object?,CultureInfo,string?>? EnumFormatter(Type type)
    {
        type=Nullable.GetUnderlyingType(type)??type;
        if(!type.IsEnum)return null;
        return enumLabels.GetValue(type,BuildEnum).Format;
    }

    private static EnumLabels BuildEnum(Type type)
    {
        var labels=new Dictionary<object,Func<CultureInfo,string?>>();
        foreach(var field in type.GetFields(BindingFlags.Public|BindingFlags.Static).OrderBy(f=>f.MetadataToken))
        {
            var label=Label(field);
            if(label is not null)labels.TryAdd(field.GetValue(null)!,label);
        }
        Func<object?,CultureInfo,string?> exact=(value,culture)=>
            value is not null&&labels.TryGetValue(value,out var label)?label(culture):null;
        if(!type.IsDefined(typeof(FlagsAttribute),false))
            return new(labels.Count==0?null:exact);
        return (EnumLabels)typeof(ReflectionPresentation).GetMethod(nameof(BuildFlags),BindingFlags.NonPublic|BindingFlags.Static)!
            .MakeGenericMethod(type).Invoke(null,[exact])!;
    }

    private static EnumLabels BuildFlags<T>(Func<object?,CultureInfo,string?> exact) where T:struct,Enum
        => new((value,culture)=>value is T v?InspectionRuntime.FormatFlags(v,
            ReflectionFlagsPlan<T>.Bits(v),ReflectionFlagsPlan<T>.FromBits,exact,culture):null);
}
