using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Collections.Immutable;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace StructuralInspection.Generator;

[Generator(LanguageNames.CSharp)]
public sealed partial class InspectionGenerator : IIncrementalGenerator
{
    private const string Prefix = "StructuralInspection.";
    private static readonly DiagnosticDescriptor Unsupported = new(
        "SI001", "Unsupported inspection type", "{0}", "StructuralInspection",
        DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor InvalidDisplay = new(
        "SI002", "Invalid display resource", "{0}", "StructuralInspection",
        DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor MissingResourceKey = new(
        "SI003", "Missing resource definition", "{0}", "StructuralInspection",
        DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidFormat = new(
        "SI005", "Invalid inspection format", "{0}", "StructuralInspection",
        DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var roots = context.SyntaxProvider.ForAttributeWithMetadataName(
            Prefix + "GenerateInspectionAttribute", static (_, _) => true,
            static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol).Collect();

        var catalogs = context.SyntaxProvider.ForAttributeWithMetadataName(
            Prefix + "GenerateFieldCatalogAttribute", static (_, _) => true,
            static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol).Collect();
        roots = roots.Combine(catalogs).Select(static (pair, _) => pair.Left.AddRange(pair.Right));

        var resources = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => new ResourceFile(file.Path, file.GetText(ct)?.ToString()))
            .Collect();
        var input = roots.Combine(context.CompilationProvider).Combine(resources);
        context.RegisterSourceOutput(input, static (ctx, input) =>
        {
            var symbols = input.Left.Left;
            if (symbols.IsDefaultOrEmpty) return;
            var emitter = new Emitter(ctx, input.Left.Right, input.Right);
            foreach (var symbol in symbols.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                         .OrderBy(s => s.ToDisplayString(), StringComparer.Ordinal))
                emitter.AddRoot(symbol);
            emitter.Emit();
        });
    }

    private sealed class ResourceFile
    {
        public ResourceFile(string path, string? text)
        {
            Path = path;
            Name = System.IO.Path.GetFileNameWithoutExtension(path);
            Directory = System.IO.Path.GetDirectoryName(path) ?? "";
            if (text is null) { Error = "Unable to read resource file."; return; }
            try
            {
                using var input = new StringReader(text);
                using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                var doc = XDocument.Load(reader);
                if (doc.Root?.Name.LocalName != "root") { Error = "Invalid .resx root."; return; }
                Keys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var data in doc.Root.Elements("data"))
                {
                    var key = (string?)data.Attribute("name");
                    if (key != null && data.Element("value") != null) Keys.Add(key);
                }
            }
            catch (XmlException ex) { Error = ex.Message; }
        }
        public string Path { get; }
        public string Name { get; }
        public string Directory { get; }
        public HashSet<string>? Keys { get; }
        public string? Error { get; }
    }

    private sealed class Node
    {
        public Node(ITypeSymbol type, bool atomic, int id, string? valueFormat, string? elementFormat, string? keyFormat)
        { Type = type; Atomic = atomic; Id = id; ValueFormat = valueFormat; ElementFormat = elementFormat; KeyFormat = keyFormat; }
        public readonly string? ValueFormat, ElementFormat, KeyFormat;
        public readonly ITypeSymbol Type;
        public readonly bool Atomic;
        public readonly int Id;
        public string Name => Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        public string S => "Schema_" + Id;
        public string? SchemaExpression;

        // Preserve the actual declared shape for typed selectors, including nullable
        // wrappers and the key chosen by the same sequence plan.
        public bool IsScalar;
        public Node? Underlying, Element;
        public ISymbol? Key;
        public List<(ISymbol Member, Node Shape)>? Fields;
    }

    private sealed partial class Emitter
    {
        private readonly SourceProductionContext context;
        private bool typedSelectors;
        private readonly List<Node> nodes = new();
        private readonly List<Node> roots = new();
        private readonly StringBuilder body = new();
        private readonly Dictionary<(string Owner,string Declaring,string Name,SymbolKind Kind),string> keyGetters = new();

        private Node? currentNode;
        private bool hasUnsupported;
        private bool optionalGeneration;
        private readonly List<(string Token,Node Owner,ISymbol? Member,string Fallback)> optionalMembers=new();
        private const int MaxGeneratedShapes = 4096;
        private const int MaxTypeComponents = 128;
        private readonly Compilation compilation;
        private readonly ImmutableArray<ResourceFile> resources;
        private readonly Dictionary<INamedTypeSymbol, string> enumFormatters = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, string> resourceManagers = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, Dictionary<string,ISymbol>> automaticKeys = new(SymbolEqualityComparer.Default);
        private readonly List<(INamedTypeSymbol Resource,string Key)> addedAutomaticKeys = new();

        public Emitter(SourceProductionContext context, Compilation compilation, ImmutableArray<ResourceFile> resources)
        {
            this.context = context;
            this.compilation = compilation;
            this.resources = resources;
        }

        // Diagnostic text must remain bounded even for rejected expanding generic graphs.
        private string DiagnosticName(ISymbol symbol)
        {
            if (symbol is ITypeSymbol type)
            {
                if (IsRepresentable(type)) return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                return type is INamedTypeSymbol named
                    ? named.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                    : type.TypeKind == TypeKind.Array ? "array (unsupported element type or shape)" : type.Name;
            }
            return symbol.ContainingType is { } declaring
                ? DiagnosticName(declaring) + "." + symbol.Name
                : symbol.Name;
        }

        private string ResourceContext(INamedTypeSymbol? resource, string? key, string origin, string? pattern = null)
            => $"Resource type: {(resource is null ? "<not configured>" : DiagnosticName(resource) + " (assembly " + Q(resource.ContainingAssembly?.Identity.Name ?? "<unknown>") + ")")}; " +
               $"Resource key: {(key is null ? "<unresolved>" : Q(key))}; Configuration: {origin}" +
               (pattern is null ? "." : $"; KeyPattern: {Q(pattern)}.");

        private void DisplayDiagnostic(DiagnosticDescriptor descriptor, ISymbol symbol, string message)
        {
            if(optionalGeneration){hasUnsupported=true;return;}
            context.ReportDiagnostic(Diagnostic.Create(descriptor,
                symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None,
                $"Member: {DiagnosticName(symbol)}; {message}"));
        }

        private string MemberExpression(ISymbol property, string id)
        {
            var display = DisplayExpressions(property);
            var declaring = property.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var metadata = $"{Q(id)}, {Q(property.Name)}, typeof({declaring})";
            var projection=ProjectionArguments(property);
            return $"GeneratedSchemaFactory.{projection.Method}({metadata}" +
                (display is null ? "" : $", label: static culture => {display.Value.Explicit}") +
                projection.Arguments + ")";
        }

        private (string Method,string Arguments) ProjectionArguments(ISymbol member)
        {
            var args = new List<string>();
            var method = "Member";
            if (Attr(member,"ProjectionIgnore") != null) args.Add("projectionIgnore: true");
            if (Attr(member,"ProjectionFlatten") is { } flatten)
            {
                args.Add("projectionFlatten: true");
                if (flatten.NamedArguments.FirstOrDefault(x => x.Key == "ComposeName").Value.Value is true)
                    args.Add("composeName: true");
                if (flatten.NamedArguments.FirstOrDefault(x => x.Key == "Separator").Value.Value is string separator)
                    args.Add("separator: " + Q(separator));
                var key=flatten.NamedArguments.FirstOrDefault(x=>x.Key=="SeparatorResourceKey").Value.Value as string;
                var explicitResource=flatten.NamedArguments.FirstOrDefault(x=>x.Key=="SeparatorResourceType").Value.Value as ITypeSymbol;
                if(key is not null || explicitResource is not null)
                {
                    var resource=(explicitResource ??
                        ResourceDefault(member,out _)?.ConstructorArguments.FirstOrDefault().Value as ITypeSymbol) as INamedTypeSymbol;
                    if(flatten.NamedArguments.FirstOrDefault(x=>x.Key=="ComposeName").Value.Value is not true ||
                        string.IsNullOrWhiteSpace(key) || resource is null || resource.IsUnboundGenericType ||
                        !compilation.IsSymbolAccessibleWithin(resource,compilation.Assembly))
                        DisplayDiagnostic(InvalidDisplay,member,"Invalid flatten separator resource. Specify ComposeName=true, a nonempty SeparatorResourceKey and an accessible resource type.");
                    else
                    {
                        method="MemberWithSeparator";
                        args.Add($"separatorProvider: static culture => {GetResourceManager(resource)}.GetString({Q(key!)}, culture)");
                    }
                }
            }
            if (Attr(member,"ProjectionAsList") != null) args.Add("projectionAsList: true");
            var display = member.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "System.ComponentModel.DataAnnotations.DisplayAttribute");
            if (display?.NamedArguments.FirstOrDefault(x => x.Key == "Order").Value.Value is int order)
                args.Add("projectionOrder: " + order.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return (method,args.Count == 0 ? "" : ", " + string.Join(", ",args));
        }

        private AttributeData? ResourceDefault(ISymbol symbol, out string origin)
        {
            const string attribute = Prefix + "PresentationResourceAttribute";
            var defaults = symbol.ContainingType.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == attribute);
            if (defaults != null)
            {
                origin = "PresentationResource on type " + DiagnosticName(symbol.ContainingType);
                return defaults;
            }
            defaults = symbol.ContainingAssembly.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == attribute);
            origin = defaults == null ? "no PresentationResource default"
                : "PresentationResource on assembly " + Q(symbol.ContainingAssembly.Identity.Name);
            return defaults;
        }

        private static string ResourceTypeName(INamedTypeSymbol type)
        {
            var names = new Stack<string>();
            for (INamedTypeSymbol? t = type; t != null; t = t.ContainingType) names.Push(t.Name);
            return string.Join("_", names);
        }

        private (string Ambient, string Explicit)? DisplayExpressions(ISymbol symbol)
        {
            var display = symbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "System.ComponentModel.DataAnnotations.DisplayAttribute");
            var explicitKey = symbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == Prefix + "PresentationResourceKeyAttribute");
            var name = display?.NamedArguments.FirstOrDefault(x => x.Key == "Name").Value.Value as string;
            var resource = display?.NamedArguments.FirstOrDefault(x => x.Key == "ResourceType").Value.Value as INamedTypeSymbol;
            if (explicitKey != null && (name != null || resource != null))
            {
                DisplayDiagnostic(InvalidDisplay, symbol, "Conflicting Display and PresentationResourceKey attributes. Fix: remove one explicit display-name configuration.");
                return null;
            }
            if (name != null && resource == null && explicitKey == null) return (Q(name), Q(name));
            bool automatic = false;
            string origin = "DisplayAttribute";
            string? keyPattern = null;
            if (resource == null)
            {
                var defaults = ResourceDefault(symbol, out origin);
                resource = explicitKey?.NamedArguments.FirstOrDefault(x => x.Key == "ResourceType").Value.Value as INamedTypeSymbol
                    ?? defaults?.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol;
                if (explicitKey != null)
                {
                    name = explicitKey.ConstructorArguments.FirstOrDefault().Value as string;
                    origin = explicitKey.NamedArguments.FirstOrDefault(x => x.Key == "ResourceType").Value.Value is INamedTypeSymbol
                        ? "PresentationResourceKey.ResourceType" : "PresentationResourceKey; resource type from " + origin;
                }
                else if (defaults != null)
                {
                    automatic = true;
                    var pattern = defaults.NamedArguments.FirstOrDefault(x => x.Key == "KeyPattern");
                    keyPattern = pattern.Key == null ? ResourceKeyPattern.Default : pattern.Value.Value as string;
                    try
                    {
                        name = ResourceKeyPattern.Expand(keyPattern,
                            ResourceTypeName(symbol.ContainingType), symbol.Name,
                            symbol.ContainingNamespace.IsGlobalNamespace ? "" : symbol.ContainingNamespace.ToDisplayString());
                    }
                    catch (ArgumentException ex)
                    {
                        DisplayDiagnostic(InvalidDisplay, symbol, $"Invalid resource key pattern. {ResourceContext(resource, name, origin, keyPattern)} Reason: {ex.Message} Fix: use a nonempty KeyPattern with supported tokens {{Type}}, {{Member}}, {{Namespace}}.");
                        return null;
                    }
                }
                else return null;
            }

            var getter = name is null || resource == null ? null : resource.GetMembers(name).OfType<IPropertySymbol>()
                .FirstOrDefault(p => p.IsStatic && !p.IsIndexer &&
                    p.Type.SpecialType == SpecialType.System_String &&
                    p.GetMethod?.DeclaredAccessibility == Accessibility.Public);
            if (string.IsNullOrWhiteSpace(name) || getter is null || resource == null ||
                !compilation.IsSymbolAccessibleWithin(resource, compilation.Assembly) ||
                !compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly))
            {
                string reason;
                string fix;
                if (resource is null)
                {
                    reason = "Display resource type is not configured.";
                    fix = "Set PresentationResource on the declaring type or assembly, or specify ResourceType on PresentationResourceKey.";
                }
                else if (!compilation.IsSymbolAccessibleWithin(resource, compilation.Assembly))
                {
                    reason = "Display resource type is not accessible from the consuming assembly.";
                    fix = "Make the resource type accessible (public for a separate assembly), or select an accessible resource type.";
                }
                else if (string.IsNullOrWhiteSpace(name))
                {
                    reason = "Display resource key is missing or empty.";
                    fix = "Specify a nonempty resource key in Display.Name or PresentationResourceKey, or correct KeyPattern.";
                }
                else
                {
                    var found = resource.GetMembers(name!);
                    if (found.IsEmpty)
                    {
                        reason = "Display resource property is missing.";
                        fix = "If .resx-backed, add the key to the neutral .resx and regenerate the strongly typed resource class with a public getter; otherwise define the required property. Or correct the configured key.";
                    }
                    else
                    {
                        reason = "Display resource property is invalid. Found: " +
                            string.Join(", ", found.Take(3).Select(m => m is IPropertySymbol p
                                ? $"{(p.IsStatic ? "static" : "instance")} {DiagnosticName(p.Type)} {p.Name} (property: {p.DeclaredAccessibility}; getter: {p.GetMethod?.DeclaredAccessibility.ToString() ?? "none"}; indexer: {p.IsIndexer})"
                                : $"{m.Kind} {m.Name}")) + (found.Length > 3 ? ", ..." : "") + ".";
                        fix = "Provide an accessible public static string getter (not an indexer), or correct the configured key.";
                    }
                }
                var expected = string.IsNullOrWhiteSpace(name) ? "" : $" Expected: public static string property {Q(name!)} with a public getter.";
                DisplayDiagnostic(InvalidDisplay, symbol, $"{reason} {ResourceContext(resource, name, origin, keyPattern)}{expected} Fix: {fix}");
                return null;
            }

            if (automatic)
            {
                if (!automaticKeys.TryGetValue(resource, out var keys))
                    automaticKeys.Add(resource, keys = new Dictionary<string,ISymbol>(StringComparer.Ordinal));
                if (keys.TryGetValue(name!, out var previous))
                {
                    if (!SymbolEqualityComparer.Default.Equals(previous, symbol.OriginalDefinition))
                        DisplayDiagnostic(InvalidDisplay, symbol, $"Automatic resource key collision with {DiagnosticName(previous)}. {ResourceContext(resource, name, origin, keyPattern)} Fix: use a distinct KeyPattern or explicitly select a key with PresentationResourceKey.");
                }
                else
                {
                    keys.Add(name!, symbol.OriginalDefinition);
                    addedAutomaticKeys.Add((resource, name!));
                }
            }

            // AdditionalFiles is optional. Only a local neutral file following the
            // documented naming convention is checked; translations may fall back.
            if (SymbolEqualityComparer.Default.Equals(resource.ContainingAssembly, compilation.Assembly))
            {
                var candidates = resources.Where(r => r.Name == resource.Name).ToArray();
                if (candidates.Length > 1)
                    DisplayDiagnostic(MissingResourceKey, symbol, $"Ambiguous neutral .resx files. {ResourceContext(resource, name, origin, keyPattern)} Candidates: {string.Join(", ", candidates.Select(r => r.Path).OrderBy(p => p, StringComparer.Ordinal).Select(Q))}. Fix: register only the intended neutral .resx as AdditionalFiles.");
                else if (candidates.Length == 1)
                {
                    var file = candidates[0];
                    if (file.Error != null || file.Keys?.Contains(name!) != true)
                        DisplayDiagnostic(MissingResourceKey, symbol,
                            $"{(file.Error is null ? "Neutral .resx key is missing." : "Neutral .resx is invalid.")} {ResourceContext(resource, name, origin, keyPattern)} File: {Q(file.Path)}." +
                            (file.Error is null
                                ? $" Fix: add a <data name={Q(name!)}> entry with a <value> to this neutral .resx, or correct the configured key."
                                : $" Reason: {Q(file.Error)}. Fix: correct the XML in this neutral .resx."));
                }
            }
            var resourceName = resource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var manager = GetResourceManager(resource);
            return ($"{resourceName}.{Prop(getter)}", $"{manager}.GetString({Q(name!)}, culture)");
        }

        private string GetResourceManager(INamedTypeSymbol resource)
        {
            var resourceName = resource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var property = resource.GetMembers("ResourceManager").OfType<IPropertySymbol>()
                .FirstOrDefault(p => p.IsStatic && !p.IsIndexer && p.GetMethod != null &&
                    p.Type.ToDisplayString() == "System.Resources.ResourceManager" &&
                    compilation.IsSymbolAccessibleWithin(p.GetMethod, compilation.Assembly));
            if (property != null) return resourceName + "." + Prop(property);
            if (resourceManagers.TryGetValue(resource, out var existing)) return existing;
            var field = "DisplayResources_" + resourceManagers.Count;
            resourceManagers.Add(resource, field);
            body.AppendLine($"private static readonly global::System.Resources.ResourceManager {field} = new global::System.Resources.ResourceManager(typeof({resourceName}));");
            return field;
        }

        private static bool IsFlags(ITypeSymbol type) => type.TypeKind == TypeKind.Enum &&
            type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");

        // Normalize to the actual underlying width before widening to ulong.
        // In particular, a negative signed byte must not introduce 56 extra bits.
        private static string FlagBits(INamedTypeSymbol type, string value)
        {
            var unsigned = type.EnumUnderlyingType!.SpecialType switch
            {
                SpecialType.System_SByte or SpecialType.System_Byte => "byte",
                SpecialType.System_Int16 or SpecialType.System_UInt16 => "ushort",
                SpecialType.System_Int32 or SpecialType.System_UInt32 => "uint",
                SpecialType.System_Int64 or SpecialType.System_UInt64 => "ulong",
                _ => throw new InvalidOperationException("Unsupported enum underlying type.")
            };
            return $"unchecked((ulong)({unsigned})({value}))";
        }

        private static string FlagFromBits(INamedTypeSymbol type)
            => $"static bits => unchecked(({type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})bits)";

        // Only declared, annotated constants receive a label. Alias values share
        // identity; the first annotated declaration wins. Other values use Enum.ToString().
        private string EnumFormatter(ITypeSymbol type)
        {
            if (type is not INamedTypeSymbol named || type.TypeKind != TypeKind.Enum) return "null";
            if (enumFormatters.TryGetValue(named, out var existing)) return existing;
            var method = "DisplayEnum_" + enumFormatters.Count;
            enumFormatters.Add(named, method);
            var typeName = named.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var cases = new List<string>();
            var seen = new HashSet<object>();
            foreach (var field in named.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
            {
                var display = DisplayExpressions(field);
                if (display != null && field.ConstantValue != null && seen.Add(field.ConstantValue))
                    cases.Add($"{typeName}.@{field.Name} => {display.Value.Explicit},");
            }
            var flags = IsFlags(named);
            var exact = flags ? method + "_Exact" : method;
            if (cases.Count != 0)
            {
                body.AppendLine($"private static string {exact}(object value, global::System.Globalization.CultureInfo culture) => value is {typeName} typed ? typed switch {{");
                foreach (var item in cases) body.AppendLine(item);
                body.AppendLine("_ => null } : null;");
            }
            if (flags)
            {
                var lookup = cases.Count == 0 ? "null" : exact;
                body.AppendLine($"private static string {method}(object value, global::System.Globalization.CultureInfo culture) => value is {typeName} typed ? InspectionRuntime.FormatFlags<{typeName}>(typed, {FlagBits(named, "typed")}, {FlagFromBits(named)}, {lookup}, culture) : null;");
                return method;
            }
            if (cases.Count != 0) return method;
            enumFormatters[named] = "null";
            return "null";
        }

        public void AddRoot(INamedTypeSymbol symbol)
        {
            if (symbol.IsGenericType || symbol.IsRefLikeType || !IsAccessible(symbol))
            { Error(symbol, "Inspection roots must be accessible, non-generic and boxable types. Fix: generate inspection for an accessible, non-generic containing model instead."); return; }
            if (Attr(symbol, "GenerateFieldCatalog") is { } catalog)
            {
                for (var type = symbol; type != null; type = type.ContainingType)
                {
                    if (type.DeclaringSyntaxReferences.Any(r =>
                        r.GetSyntax(context.CancellationToken) is not TypeDeclarationSyntax declaration ||
                        !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)))
                    {
                        Error(type, "GenerateFieldCatalog requires a partial type. Fix: mark the model and its containing types partial.");
                        return;
                    }
                }
                if (symbol.IsStatic || symbol.Name == "CreateFieldCatalog" || symbol.GetMembers("CreateFieldCatalog").Length != 0)
                {
                    Error(symbol, "GenerateFieldCatalog requires a non-static model with no CreateFieldCatalog member. Fix: rename the conflicting member or use ReflectionInspection.");
                    return;
                }
                typedSelectors |= WantsTypedFields(catalog);
                if (!ValidId(catalog.ConstructorArguments.FirstOrDefault().Value as string))
                {
                    Error(symbol, "Invalid catalog ID. Fix: provide a nonblank, well-formed Unicode string.");
                    return;
                }
            }
            roots.Add(Get(symbol));
        }

        private static bool ValidId(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            for (int i = 0; i < value!.Length; i++)
            {
                if (!char.IsSurrogate(value[i])) continue;
                if (!char.IsSurrogatePair(value, i)) return false;
                i++;
            }
            return true;
        }

        private string FieldIdArgument(ISymbol member)
        {
            if (Attr(member, "FieldId") is not { } attribute) return "";
            string? id = attribute.ConstructorArguments.FirstOrDefault().Value as string;
            if (ValidId(id)) return ", fieldId:" + Q(id!);
            Error(member, "Invalid FieldId. Fix: provide a nonblank, well-formed Unicode string.");
            return "";
        }

        private void EmitCatalog(Node node, AttributeData attribute)
        {
            var symbol = (INamedTypeSymbol)node.Type;
            var id = (string)attribute.ConstructorArguments[0].Value!;
            var source = new StringBuilder("// <auto-generated/>\n#nullable enable\n");
            if (!symbol.ContainingNamespace.IsGlobalNamespace)
                source.AppendLine($"namespace {symbol.ContainingNamespace.ToDisplayString()};");
            var hierarchy = new Stack<INamedTypeSymbol>();
            for (var t = symbol; t != null; t = t.ContainingType) hierarchy.Push(t);
            foreach (var t in hierarchy)
            {
                var kind = t.TypeKind == TypeKind.Interface ? "interface" : t.IsValueType ? "struct" : "class";
                var record = t.IsRecord ? "record " : "";
                source.AppendLine($"partial {record}{kind} @{t.Name} {{");
            }
            source.AppendLine("/// <summary>入力値を読まずに論理項目の定義を取得します。</summary>");
            source.AppendLine("/// <param name=\"options\">実効スキーマに適用する比較設定。null は既定設定。</param>");
            source.AppendLine($"public static global::StructuralInspection.FieldCatalog<{node.Name}> CreateFieldCatalog(global::StructuralInspection.InspectionConfiguration? options = null)");
            source.AppendLine($"    => global::StructuralInspection.GeneratedInspectionExtensions.ConfiguredSchemas.{node.S}.CreateFieldCatalog(new global::StructuralInspection.CatalogId({Q(id)}), options);");
            var extensions = new StringBuilder();
            if (WantsTypedFields(attribute)) EmitTypedFields(source, node, id, extensions);
            source.Append('}', hierarchy.Count);
            if (extensions.Length > 0) source.AppendLine().Append(extensions);
            context.AddSource($"StructuralInspection.FieldCatalog.{node.S}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        private static bool IsAccessible(INamedTypeSymbol symbol)
        {
            for (var t = symbol; t != null; t = t.ContainingType)
                if (t.IsFileLocal || (t.DeclaredAccessibility != Accessibility.Public &&
                    t.DeclaredAccessibility != Accessibility.Internal)) return false;
            return true;
        }

        private void Error(ISymbol symbol, string message)
        {
            hasUnsupported = true;
            if(optionalGeneration)return;
            context.ReportDiagnostic(Diagnostic.Create(Unsupported,
                symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None,
                $"Subject: {DiagnosticName(symbol)}; " + (currentNode is null ? "" : $"Inspection shape: {DiagnosticName(currentNode.Type)}; ") + message));
        }

        // Finite, deterministic source-generation bounds. Do not stringify an
        // unbounded constructed generic type while reporting the error.
        private bool IsRepresentable(ITypeSymbol type)
        {
            var pending = new Stack<ITypeSymbol>();
            pending.Push(type);
            int remaining = MaxTypeComponents;
            while (pending.Count != 0)
            {
                if (--remaining < 0) return false;
                var current = pending.Pop();
                if (current.IsRefLikeType || current.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.TypeParameter or TypeKind.Error)
                    return false;
                if (current is IArrayTypeSymbol array) pending.Push(array.ElementType);
                else if (current is INamedTypeSymbol named)
                {
                    if (named.IsFileLocal || !compilation.IsSymbolAccessibleWithin(named,compilation.Assembly)) return false;
                    foreach (var arg in named.TypeArguments) pending.Push(arg);
                    if (named.ContainingType != null) pending.Push(named.ContainingType);
                }
            }
            return true;
        }

        private static AttributeData? Attr(ISymbol symbol, string shortName)
            => symbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == Prefix + shortName + "Attribute");

        private Node Get(ITypeSymbol type, bool atomic = false, string? valueFormat = null,
            string? elementFormat = null, string? keyFormat = null, bool forceStructural=false)
        {
            if (!IsRepresentable(type))
            {
                Error(type, "Inspection requires accessible boxable closed types with at most 128 type components. Fix: use an accessible closed declared type and reduce recursive generic expansion.");
                return new Node(compilation.GetSpecialType(SpecialType.System_Object),true,nodes.Count,null,null,null);
            }
            bool typeAtomic=Attr(type,"InspectionAtomic")!=null;
            bool typeStructural=Attr(type,"InspectionStructural")!=null;
            if(typeAtomic&&typeStructural)Error(type,"Conflicting InspectionAtomic and InspectionStructural attributes. Fix: remove one decomposition attribute.");
            forceStructural=forceStructural||(!atomic&&typeStructural);
            atomic=!forceStructural&&(atomic||typeAtomic);
            if(forceStructural&&(KnownScalar(type)||IsFlags(type)||
                type is INamedTypeSymbol nullable&&nullable.OriginalDefinition.SpecialType==SpecialType.System_Nullable_T||
                Interface(type,"IReadOnlyCollection",1)!=null||Interface(type,"IReadOnlyDictionary",2)!=null))
                Error(type,"Explicit InspectionStructural decomposition of this shape is not supported. Fix: remove InspectionStructural and use the built-in shape policy.");
            var existing = nodes.FirstOrDefault(n => n.Atomic == atomic &&
                n.ValueFormat == valueFormat && n.ElementFormat == elementFormat && n.KeyFormat == keyFormat &&
                SymbolEqualityComparer.Default.Equals(n.Type, type));
            if (existing != null) return existing;
            if (nodes.Count >= MaxGeneratedShapes)
            {
                Error(type, "Inspection schema exceeds 4096 distinct generated shapes. Fix: simplify the declared model graph or use InspectionAtomic for appropriate subtrees.");
                return new Node(compilation.GetSpecialType(SpecialType.System_Object),true,nodes.Count,null,null,null);
            }
            var node = new Node(type, atomic, nodes.Count, valueFormat, elementFormat, keyFormat);
            nodes.Add(node);
            return node;
        }

        private static ITypeSymbol Unwrap(ITypeSymbol type) =>
            type is INamedTypeSymbol n && n.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                ? n.TypeArguments[0] : type;

        private static bool KnownScalar(ITypeSymbol type)
        {
            type = Unwrap(type);
            if (type.TypeKind == TypeKind.Enum) return !IsFlags(type);
            return type is INamedTypeSymbol named && named.ContainingType is null &&
                KnownScalarTypes.Contains(named.ContainingNamespace.ToDisplayString() + "." + named.MetadataName);
        }

        private static bool ScalarShape(ITypeSymbol type, bool atomic = false)
            => atomic || Attr(type,"InspectionAtomic") != null || KnownScalar(type);

        private static ITypeSymbol MemberType(ISymbol member) => member switch
        {
            IPropertySymbol p => p.Type,
            IFieldSymbol f => f.Type,
            _ => throw new InvalidOperationException("Not an inspection member.")
        };

        private Node PropertyNode(ISymbol p)
        {
            bool memberAtomic=Attr(p,"InspectionAtomic")!=null;
            bool memberStructural=Attr(p,"InspectionStructural")!=null;
            if(memberAtomic&&memberStructural)Error(p,"Conflicting InspectionAtomic and InspectionStructural attributes. Fix: remove one decomposition attribute.");
            bool atomic=memberAtomic||(!memberStructural&&Attr(MemberType(p),"InspectionAtomic")!=null);
            var map = atomic ? null : Interface(MemberType(p), "IReadOnlyDictionary", 2);
            var set = atomic ? null : Interface(MemberType(p), "IReadOnlySet", 1);
            var collection = atomic ? null : Interface(MemberType(p), "IReadOnlyCollection", 1);
            ITypeSymbol? elementType = map?.TypeArguments[1] ?? set?.TypeArguments[0] ?? collection?.TypeArguments[0];
            ITypeSymbol? keyType = map?.TypeArguments[0] ?? set?.TypeArguments[0];
            if (keyType == null && elementType is INamedTypeSymbol item)
            {
                var keys = Members(item).Where(x => Attr(x, "InspectionKey") != null).ToArray();
                if (keys.Length == 1) keyType = MemberType(keys[0]);
            }

            string?[] formats = new string?[3];
            var display = p.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() ==
                "System.ComponentModel.DataAnnotations.DisplayFormatAttribute");
            if (display != null)
            {
                if (!ScalarShape(MemberType(p), atomic)) FormatError(p, "DisplayFormat applies only to a Scalar member. Fix: remove DisplayFormat, select an Element or Key PresentationFormatter, or use InspectionAtomic when scalar comparison is appropriate.");
                else
                {
                    var format = display.NamedArguments.FirstOrDefault(x => x.Key == "DataFormatString").Value.Value as string;
                    var nullText = display.NamedArguments.FirstOrDefault(x => x.Key == "NullDisplayText").Value.Value as string;
                    if (format != null)
                    {
                        try { _ = string.Format(System.Globalization.CultureInfo.InvariantCulture, format, new object()); }
                        catch (FormatException) { FormatError(p, $"Invalid DataFormatString: {Q(format)}. Expected: a valid composite format with argument index 0. Fix: use a format such as {{0:F2}}."); }
                    }
                    if (format != null || nullText != null)
                        formats[0] = $"static (value,culture) => value is null ? {(nullText == null ? "null" : Q(nullText))} : {(format == null ? "null" : "global::System.String.Format(culture," + Q(format) + ",value)")}";
                }
            }
            foreach (var attr in p.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() == Prefix + "PresentationFormatterAttribute"))
            {
                var target = attr.NamedArguments.FirstOrDefault(x => x.Key == "Target").Value.Value;
                int slot = target is int i ? i : 0;
                if (slot < 0 || slot > 2) { FormatError(p, $"Unknown PresentationFormatTarget: {slot}. Fix: specify Value, Element or Key."); continue; }
                var type = slot == 0 ? MemberType(p) : slot == 1 ? elementType : keyType;
                if (type == null || slot != 2 && !ScalarShape(type, slot == 0 && atomic))
                { FormatError(p, $"Invalid formatter target {(InspectionTargetName(slot))}; target type: {(type is null ? "<not available>" : DiagnosticName(type))}. Expected: an existing scalar value or supported key. Fix: select a valid target, or use InspectionAtomic when scalar comparison is appropriate."); continue; }
                if (formats[slot] != null)
                { FormatError(p, $"Multiple formatters configured for target {InspectionTargetName(slot)}. Fix: retain only one DisplayFormat or PresentationFormatter for that target."); continue; }
                var formatter = attr.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol;
                var contract = compilation.GetTypeByMetadataName(Prefix + "IPresentationFormatter`1");
                if (formatter == null || contract == null || formatter.IsUnboundGenericType || formatter.IsAbstract || formatter.IsStatic || formatter.TypeKind == TypeKind.Interface ||
                    !compilation.IsSymbolAccessibleWithin(formatter, compilation.Assembly) ||
                    !formatter.AllInterfaces.Any(x => SymbolEqualityComparer.Default.Equals(x, contract.Construct(type))))
                { FormatError(p, $"Formatter: {(formatter is null ? "<unresolved>" : DiagnosticName(formatter))}; target: {InspectionTargetName(slot)}. Expected: accessible concrete IPresentationFormatter<{DiagnosticName(type)}>. Fix: implement the exact target-type interface or select the correct formatter."); continue; }
                string formatterName = formatter.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                string typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                formats[slot] = $"static (value,culture) => InspectionRuntime.FormatValue<{formatterName},{typeName}>(value,culture)";
            }
            if(memberStructural&&formats[0]!=null)FormatError(p,"InspectionStructural conflicts with a scalar value formatter. Fix: remove the value formatter or the structural override.");
            return Get(MemberType(p), memberAtomic, formats[0], formats[1], formats[2], memberStructural);
        }

        private static string InspectionTargetName(int slot) => slot == 0 ? "Value" : slot == 1 ? "Element" : "Key";

        private void FormatError(ISymbol p, string message)
            => DisplayDiagnostic(InvalidFormat, p, $"Declared member type: {DiagnosticName(MemberType(p))}; {message}");

        private static string Q(string value) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true);
        private static string Prop(ISymbol p) => "@" + p.Name;
        private static string ReadMember(string receiver,ITypeSymbol owner,ISymbol member)
            => SymbolEqualityComparer.Default.Equals(owner,member.ContainingType)
                ? receiver+"."+Prop(member)
                : "(("+TypeName(member.ContainingType)+")"+receiver+")."+Prop(member);


        private List<ISymbol> Members(INamedTypeSymbol type)
        {
            if(type.IsTupleType && type.TupleUnderlyingType is INamedTypeSymbol underlying)type=underlying;
            var candidates = new Dictionary<string,List<ISymbol>>(StringComparer.Ordinal);
            IEnumerable<INamedTypeSymbol> Owners()
            {
                if(type.TypeKind==TypeKind.Interface)
                {
                    yield return type;
                    foreach(var parent in type.AllInterfaces) yield return parent;
                }
                else
                    for(var current=type;current!=null;current=current.BaseType)yield return current;
            }
            foreach(var owner in Owners())
                foreach(var member in owner.GetMembers())
                {
                    bool eligible=member switch
                    {
                        IPropertySymbol p => !p.IsStatic&&!p.IsIndexer&&
                            p.GetMethod?.DeclaredAccessibility==Accessibility.Public&&
                            p.ExplicitInterfaceImplementations.IsEmpty,
                        IFieldSymbol f => !f.IsStatic&&f.DeclaredAccessibility==Accessibility.Public&&
                            (owner.IsTupleType?f.CorrespondingTupleField is null||SymbolEqualityComparer.Default.Equals(f,f.CorrespondingTupleField):!f.IsImplicitlyDeclared),
                        _ => false
                    };
                    if(!eligible)continue;
                    if(!candidates.TryGetValue(member.Name,out var list))
                        candidates.Add(member.Name,list=new List<ISymbol>());
                    list.Add(member);
                }

            bool Inherits(INamedTypeSymbol derived,INamedTypeSymbol parent)
            {
                if(derived.AllInterfaces.Any(i=>SymbolEqualityComparer.Default.Equals(i,parent)))return true;
                for(var b=derived.BaseType;b!=null;b=b.BaseType)
                    if(SymbolEqualityComparer.Default.Equals(b,parent))return true;
                return false;
            }
            var result=new List<ISymbol>();
            foreach(var pair in candidates)
            {
                var maximal=pair.Value.Where(member=>!pair.Value.Any(other=>
                    !SymbolEqualityComparer.Default.Equals(other.ContainingType,member.ContainingType)&&
                    Inherits(other.ContainingType,member.ContainingType))).ToArray();
                if(maximal.Length!=1)
                {
                    Error(type,"Ambiguous inherited inspection member: "+pair.Key);
                    continue;
                }
                result.Add(maximal[0]);
            }
            return result;
        }

        private INamedTypeSymbol? Interface(ITypeSymbol type, string name, int arity, string ns = "System.Collections.Generic")
        {
            bool Match(INamedTypeSymbol t) =>
                t.Name == name && t.Arity == arity &&
                t.ContainingNamespace.ToDisplayString() == ns;
            var matches=type.AllInterfaces.Where(Match).ToList();
            if(type is INamedTypeSymbol named && Match(named)) matches.Add(named);
            var distinct=matches.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToArray();
            if(distinct.Length>1)
            {
                Error(type,"Ambiguous collection domain: "+name);
                return null;
            }
            return distinct.SingleOrDefault();
        }

        // Optional ignored-member graphs are generated transactionally after
        // mandatory schemas. An unsupported optional graph cannot invalidate
        // default generation; Include will reject its unavailable descriptor.
        private void EmitOptionalMembers()
        {
            for(int i=0;i<optionalMembers.Count;i++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                var request=optionalMembers[i];
                int nodeCount=nodes.Count,bodyLength=body.Length,requestCount=optionalMembers.Count;
                var oldEnums=enumFormatters.ToArray();
                var oldResources=resourceManagers.ToArray();
                var oldKeyGetters=keyGetters.ToArray();
                var oldKeyCount=addedAutomaticKeys.Count;
                string replacement=request.Fallback;
                optionalGeneration=true;
                try
                {
                    var node=request.Member is { } member?PropertyNode(member):Get(request.Owner.Type,forceStructural:true);
                    for(int j=nodeCount;j<nodes.Count&&!hasUnsupported;j++)
                    {
                        currentNode=nodes[j];
                        Generate(currentNode);
                        currentNode=null;
                    }
                    if(!hasUnsupported)
                    {
                        if(request.Member is { } p)
                        {
                            var id=Attr(p,"InspectionId")?.ConstructorArguments.FirstOrDefault().Value as string??p.Name;
                            var expression=MemberExpression(p,id);
                            if(!hasUnsupported)replacement=$"GeneratedMember<{request.Owner.Name}>.Create<{node.Name}>({expression}, {GetterExpression(request.Owner.Type,p)}, static () => {node.S}, ignored:true, field:{(p is IFieldSymbol?"true":"false")}, keyFormatter:{EnumFormatter(Unwrap(MemberType(p)))}{FieldIdArgument(p)})";
                        }
                        else replacement=$"static () => {node.S}";
                    }
                    if(hasUnsupported)
                    {
                        nodes.RemoveRange(nodeCount,nodes.Count-nodeCount);
                        body.Length=bodyLength;

                        optionalMembers.RemoveRange(requestCount,optionalMembers.Count-requestCount);
                        enumFormatters.Clear();foreach(var pair in oldEnums)enumFormatters.Add(pair.Key,pair.Value);
                        resourceManagers.Clear();foreach(var pair in oldResources)resourceManagers.Add(pair.Key,pair.Value);
                        keyGetters.Clear();foreach(var pair in oldKeyGetters)keyGetters.Add(pair.Key,pair.Value);
                        for(int k=addedAutomaticKeys.Count-1;k>=oldKeyCount;k--)
                        {
                            var entry=addedAutomaticKeys[k];
                            automaticKeys[entry.Resource].Remove(entry.Key);
                        }
                        addedAutomaticKeys.RemoveRange(oldKeyCount,addedAutomaticKeys.Count-oldKeyCount);
                        replacement=request.Fallback;
                    }
                }
                finally{currentNode=null;optionalGeneration=false;hasUnsupported=false;}
                foreach(var n in nodes)
                    if(n.SchemaExpression!=null&&n.SchemaExpression.Contains(request.Token))
                        n.SchemaExpression=n.SchemaExpression.Replace(request.Token,replacement);
            }
        }

        public void Emit()
        {
            for (var i = 0; i < nodes.Count && !hasUnsupported; i++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                currentNode=nodes[i];
                Generate(nodes[i]);
                currentNode=null;
            }
            // Unsupported schemas already have an actionable SI001 error.
            // Do not generate invalid or partially expanded C#.
            if (hasUnsupported) return;
            EmitOptionalMembers();
            var source = new StringBuilder();
            source.AppendLine("// <auto-generated/>");
            source.AppendLine("#nullable disable");
            source.AppendLine("using System;");
            source.AppendLine("using System.Collections.Generic;");
            source.AppendLine("using StructuralInspection.Generated;");
            source.AppendLine("namespace StructuralInspection;");
            source.AppendLine("internal static class GeneratedInspectionExtensions {");
            foreach (var n in roots)
            {
                if (Attr(n.Type, "GenerateFieldCatalog") is { } catalog) EmitCatalog(n, catalog);
                if (Attr(n.Type, "GenerateInspection") is null) continue;
                var descriptor = $"ConfiguredSchemas.{n.S}";
                source.AppendLine("/// <summary>宣言型の元スナップショットを取得します。</summary>");
                source.AppendLine("/// <param name=\"value\">対象値。</param>");
                source.AppendLine("/// <returns>メモ化された不変のルートノード。</returns>");
                source.AppendLine("/// <remarks>入力は不変・非循環で、結果の利用中はGetterと比較用の値が安定している必要があります。表示用の変換は後段で行います。</remarks>");
                source.AppendLine($"public static InspectionNode Inspect(this {n.Name} value) => {descriptor}.Inspect(value);");
                source.AppendLine("/// <summary>宣言型の元スナップショットを取得します。</summary>");
                source.AppendLine("/// <param name=\"value\">対象値。</param>");
                source.AppendLine("/// <param name=\"options\">比較設定。nullは既定設定。</param>");
                source.AppendLine("/// <returns>メモ化された不変のルートノード。</returns>");
                source.AppendLine("/// <remarks>入力は不変・非循環で、結果の利用中はGetterと比較用の値が安定している必要があります。表示用の変換は後段で行います。</remarks>");
                source.AppendLine($"public static InspectionNode Inspect(this {n.Name} value, InspectionConfiguration options) => {descriptor}.Inspect(value,options);");
                source.AppendLine("/// <summary>左右の元スナップショットと差分を保持し、再投影・再表示に利用します。</summary>");
                source.AppendLine("/// <param name=\"before\">変更前。</param>");
                source.AppendLine("/// <param name=\"after\">変更後。</param>");
                source.AppendLine("/// <returns>左右のルートノードとメモ化された差分を保持する比較結果。</returns>");
                source.AppendLine("/// <remarks>入力は不変・非循環で、結果の利用中は安定している必要があります。投影・表示設定の変更時に再比較する必要はありません。</remarks>");
                source.AppendLine($"public static Comparison Compare(this {n.Name} before, {n.Name} after) => {descriptor}.Compare(before,after);");
                source.AppendLine("/// <summary>左右の元スナップショットと差分を保持し、再投影・再表示に利用します。</summary>");
                source.AppendLine("/// <param name=\"before\">変更前。</param>");
                source.AppendLine("/// <param name=\"after\">変更後。</param>");
                source.AppendLine("/// <param name=\"options\">比較設定。nullは既定設定。</param>");
                source.AppendLine("/// <returns>左右のルートノードとメモ化された差分を保持する比較結果。</returns>");
                source.AppendLine("/// <remarks>入力は不変・非循環で、結果の利用中は安定している必要があります。投影・表示設定の変更時に再比較する必要はありません。</remarks>");
                source.AppendLine($"public static Comparison Compare(this {n.Name} before, {n.Name} after, InspectionConfiguration options) => {descriptor}.Compare(before,after,options);");
            }
            source.AppendLine("internal static class ConfiguredSchemas {");
            foreach(var n in nodes)
                source.AppendLine($"internal static readonly GeneratedSchema<{n.Name}> {n.S} = {n.SchemaExpression ?? $"GeneratedSchema<{n.Name}>.Unavailable()"};");
            source.AppendLine("}");
            source.Append(body).AppendLine("}");
            context.AddSource("StructuralInspection.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        private string GetterExpression(ITypeSymbol owner,ISymbol member)
        {
            if(Attr(member,"InspectionKey") is null)
                return $"static value => {ReadMember("value",owner,member)}";
            var identity=(TypeName(owner),TypeName(member.ContainingType),member.Name,member.Kind);
            if(keyGetters.TryGetValue(identity,out var existing)) return existing;
            var name="ReadKey_"+keyGetters.Count;
            keyGetters.Add(identity,name);
            body.AppendLine($"private static {TypeName(MemberType(member))} {name}({TypeName(owner)} value) => {ReadMember("value",owner,member)};");
            return name;
        }

        private static string TypeName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        private void Generate(Node n)
        {
            var t = n.Type;
            if(!n.Atomic && t is IArrayTypeSymbol array && !array.IsSZArray)
            { Error(t,"Only single-dimensional zero-based arrays are supported. Fix: use a one-dimensional array or a supported collection."); return; }
            if (n.ValueFormat != null)
            {
                Scalar(n);
                return;
            }
            if (!n.Atomic && IsFlags(t))
            {
                Flags(n, (INamedTypeSymbol)t);
                return;
            }
            if (n.Atomic || KnownScalar(t))
            { Scalar(n); return; }

            if (t is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                var inner = Get(nullable.TypeArguments[0]);
                n.Underlying = inner;
                n.SchemaExpression=$"GeneratedSchemaFactory.Nullable<{inner.Name}>(static () => {inner.S})";
                return;
            }

            var mapShape=Interface(t,"IReadOnlyDictionary",2);
            var setShape=Interface(t,"IReadOnlySet",1);
            if(mapShape!=null && setShape!=null)
            { Error(t,"Ambiguous collection domains."); return; }

            var map = Interface(t, "IReadOnlyDictionary", 2);
            if (map != null)
            {
                var value = Get(map.TypeArguments[1], valueFormat: n.ElementFormat);
                var formatter=EnumFormatter(map.TypeArguments[0]);
                var scalar=ScalarShape(value.Type,value.Atomic) || value.ValueFormat != null ? "true" : "false";
                n.SchemaExpression=$"GeneratedSchemaFactory.Map<{n.Name},{TypeName(map.TypeArguments[0])},{value.Name}>(static v => v,static () => {value.S},{formatter},{n.KeyFormat ?? "null"})";
                return;
            }

            var set = Interface(t, "IReadOnlySet", 1);
            if (set != null)
            {
                var item = Get(set.TypeArguments[0], valueFormat: n.ElementFormat);
                var formatter=EnumFormatter(set.TypeArguments[0]);
                var scalar=ScalarShape(item.Type,item.Atomic) || item.ValueFormat != null ? "true" : "false";
                n.SchemaExpression=$"GeneratedSchemaFactory.Set<{n.Name},{item.Name}>(static v => v,static () => {item.S},{formatter},{n.KeyFormat ?? "null"})";
                return;
            }

            var collection = Interface(t, "IReadOnlyCollection", 1);
            if (collection != null)
            {
                var item = Get(collection.TypeArguments[0], valueFormat: n.ElementFormat);
                var keys = item.Type is INamedTypeSymbol named ? Members(named).Where(p => Attr(p, "InspectionKey") != null).ToArray() : Array.Empty<ISymbol>();
                n.Element = item;
                n.Key = keys.FirstOrDefault();
                if (keys.Length > 1) Error(item.Type, $"Multiple InspectionKey members: {string.Join(", ", keys.Select(DiagnosticName))}. Fix: keep one attribute or configure a composite key with InspectionConfiguration.");
                if(keys.Length==1&&!IsRepresentable(MemberType(keys[0])))
                { Error(keys[0],$"Inspection key type {DiagnosticName(MemberType(keys[0]))} must be boxable and accessible. Fix: select an accessible, boxable key member."); return; }
                if (keys.Length == 1)
                {
                    n.SchemaExpression=$"GeneratedSchemaFactory.KeyedSequence<{n.Name},{item.Name},{TypeName(MemberType(keys[0]))}>(static v => v,static () => {item.S},{GetterExpression(item.Type,keys[0])},{EnumFormatter(MemberType(keys[0]))},{n.KeyFormat ?? "null"})";
                }
                else
                {
                    n.SchemaExpression=$"GeneratedSchemaFactory.Sequence<{n.Name},{item.Name}>(static v => v,static () => {item.S})";
                }
                return;
            }

            if(t.AllInterfaces.Any(x=>x.SpecialType==SpecialType.System_Collections_IEnumerable)||
                t.SpecialType==SpecialType.System_Collections_IEnumerable)
            { Error(t,"An arbitrary IEnumerable is not a supported collection domain. Fix: declare a supported collection interface, such as IReadOnlyList<T>, or use InspectionAtomic for scalar comparison."); return; }

            if (t is INamedTypeSymbol record && record.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface)
            {
                var candidates=Members(record);
                if (typedSelectors) n.Fields = new();
                if(candidates.Count==0)
                    Error(record,"No eligible inspection members. Fix: expose a public readable instance property or field, or use InspectionAtomic when scalar comparison is appropriate.");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var descriptors=new List<string>();
                foreach (var p in candidates)
                {
                    var idAttribute = Attr(p, "InspectionId");
                    var id = idAttribute == null ? p.Name :
                        idAttribute.ConstructorArguments.FirstOrDefault().Value as string;
                    bool ignored=Attr(p,"InspectionIgnore")!=null;
                    if(!ValidId(id)||(!ignored&&!ids.Add(id!)))
                    {
                        if(!ignored)Error(p,$"Inspection member ID {(id is null ? "<null>" : Q(id))} is empty, malformed or duplicated in {DiagnosticName(record)}. Fix: specify a nonempty, unique InspectionId.");
                        continue;
                    }
                    var type=MemberType(p);
                    var valueType=TypeName(type);
                    var isField=p is IFieldSymbol?"true":"false";
                    if(ignored)
                    {
                        if(!IsRepresentable(type))continue;
                        var declaring=TypeName(p.ContainingType);
                        var projection=ProjectionArguments(p);
                        var name=$"GeneratedSchemaFactory.{projection.Method}({Q(id!)}, {Q(p.Name)}, typeof({declaring}){projection.Arguments})";
                        var fallback=$"GeneratedMember<{n.Name}>.Create<{valueType}>({name}, {GetterExpression(n.Type,p)}, static () => GeneratedSchema<{valueType}>.Unavailable(), ignored:true, field:{isField})";
                        var token="/*optional-member-"+optionalMembers.Count+"*/";
                        optionalMembers.Add((token,n,p,fallback));
                        descriptors.Add(token);
                        continue;
                    }
                    var expression=MemberExpression(p,id!);
                    var node=PropertyNode(p);
                    n.Fields?.Add((p, node));
                    descriptors.Add($"GeneratedMember<{n.Name}>.Create<{node.Name}>({expression}, {GetterExpression(n.Type,p)}, static () => {node.S}, field:{isField}, keyFormatter:{EnumFormatter(Unwrap(MemberType(p)))}{FieldIdArgument(p)})");
                }
                n.SchemaExpression=$"GeneratedSchema<{n.Name}>.Object({string.Join(",",descriptors)})";
                return;
            }

            Error(t, "Unsupported structural type. Fix: use a supported declared shape or InspectionAtomic when scalar comparison is appropriate.");
            Scalar(n);
        }

        private void Flags(Node n, INamedTypeSymbol type)
        {
            var formatter = EnumFormatter(type);
            var fromBits = FlagFromBits(type);
            n.SchemaExpression=$"GeneratedSchemaFactory.Flags<{n.Name}>(static v => {FlagBits(type, "v")},{fromBits},{formatter})";
        }

        private void Scalar(Node n)
        {
            n.IsScalar = true;
            // Generate an optional ordinary structural alternative only after
            // the mandatory graph has been emitted. Its failure never breaks
            // default atomic inspection.
            string alternative="null";
            if(n.Atomic && n.ValueFormat==null && !KnownScalar(n.Type) && !IsFlags(n.Type) &&
                n.Type is INamedTypeSymbol named && named.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface)
            {
                alternative="/*optional-structural-"+optionalMembers.Count+"*/";
                optionalMembers.Add((alternative,n,null,"null"));
            }
            var enumType = n.Type is INamedTypeSymbol nullable &&
                nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                ? nullable.TypeArguments[0] : n.Type;
            var standard = n.ValueFormat != null ? EnumFormatter(Unwrap(n.Type)) :
                enumType.TypeKind == TypeKind.Enum ? EnumFormatter(enumType) : "null";
            n.SchemaExpression=$"GeneratedSchema<{n.Name}>.Scalar({alternative},{n.ValueFormat ?? "null"},{standard})";
        }
    }
}
