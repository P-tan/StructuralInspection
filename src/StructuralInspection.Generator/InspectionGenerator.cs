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
using Microsoft.CodeAnalysis.Text;

namespace StructuralInspection.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class InspectionGenerator : IIncrementalGenerator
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
    private static readonly DiagnosticDescriptor UnverifiedResources = new(
        "SI004", "Resource files not verified", "{0}", "StructuralInspection",
        DiagnosticSeverity.Warning, true);

    private static readonly DiagnosticDescriptor InvalidFormat = new(
        "SI005", "Invalid inspection format", "{0}", "StructuralInspection",
        DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var roots = context.SyntaxProvider.ForAttributeWithMetadataName(
            Prefix + "GenerateInspectionAttribute", static (_, _) => true,
            static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol).Collect();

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
        public string I => "Inspect_" + Id;
        public string D => "Diff_" + Id;
        public string S => "Schema_" + Id;
        public string? SchemaExpression;
    }

    private sealed class Emitter
    {
        private readonly SourceProductionContext context;
        private readonly List<Node> nodes = new();
        private readonly List<Node> roots = new();
        private readonly StringBuilder body = new();
        private int memberCount;
        private bool hasUnsupported;
        private const int MaxGeneratedShapes = 4096;
        private const int MaxTypeComponents = 128;
        private readonly Compilation compilation;
        private readonly ImmutableArray<ResourceFile> resources;
        private readonly Dictionary<INamedTypeSymbol, string> enumFormatters = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, string> resourceManagers = new(SymbolEqualityComparer.Default);

        public Emitter(SourceProductionContext context, Compilation compilation, ImmutableArray<ResourceFile> resources)
        {
            this.context = context;
            this.compilation = compilation;
            this.resources = resources;
        }

        private void DisplayDiagnostic(DiagnosticDescriptor descriptor, ISymbol symbol, string message)
            => context.ReportDiagnostic(Diagnostic.Create(descriptor,
                symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None, message));

        private string MemberExpression(IPropertySymbol property, string id)
        {
            var display = DisplayExpressions(property);
            var declaring = property.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var metadata = $"{Q(id)}, {Q(property.Name)}, typeof({declaring})";
            var expression = display is null ? $"new Member({metadata})" :
                $"new Member({metadata}, static () => {display.Value.Ambient}, static culture => {display.Value.Explicit})";
            var field = "__member" + memberCount++;
            body.AppendLine($"private static readonly Member {field} = {expression};");
            return field;
        }

        private (string Ambient, string Explicit)? DisplayExpressions(ISymbol symbol)
        {
            var display = symbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == "System.ComponentModel.DataAnnotations.DisplayAttribute");
            if (display is null) return null;
            var name = display.NamedArguments.FirstOrDefault(x => x.Key == "Name").Value.Value as string;
            var resource = display.NamedArguments.FirstOrDefault(x => x.Key == "ResourceType").Value.Value as INamedTypeSymbol;
            if (resource is null)
                return name is null ? null : (Q(name), Q(name));

            var getter = name is null ? null : resource.GetMembers(name).OfType<IPropertySymbol>()
                .FirstOrDefault(p => p.IsStatic && !p.IsIndexer &&
                    p.Type.SpecialType == SpecialType.System_String &&
                    p.GetMethod?.DeclaredAccessibility == Accessibility.Public);
            if (string.IsNullOrWhiteSpace(name) || getter is null ||
                !compilation.IsSymbolAccessibleWithin(resource, compilation.Assembly) ||
                !compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly))
            {
                DisplayDiagnostic(InvalidDisplay, symbol,
                    $"DisplayAttribute on '{symbol.Name}' requires an accessible resource type and a public static string property named '{name}'.");
                return null;
            }

            // Explicit AdditionalFiles are the verification boundary. Match the resource
            // class simple name to a neutral .resx and its culture variants in one directory.
            var candidates = resources.Where(r => r.Name == resource.Name ||
                r.Name.StartsWith(resource.Name + ".", StringComparison.Ordinal)).ToArray();
            if (candidates.Length == 0)
                DisplayDiagnostic(UnverifiedResources, symbol,
                    $"No .resx AdditionalFiles matched '{resource.Name}'. The accessor was validated, but resource keys were not checked.");
            else if (candidates.Select(r => r.Directory).Distinct(StringComparer.Ordinal).Count() != 1)
                DisplayDiagnostic(MissingResourceKey, symbol,
                    $"Ambiguous .resx files for '{resource.Name}'; include only the resource family in one directory.");
            else
            {
                if (!candidates.Any(r => r.Name == resource.Name))
                    DisplayDiagnostic(MissingResourceKey, symbol,
                        $"Missing neutral resource file '{resource.Name}.resx'.");
                foreach (var file in candidates)
                {
                    if (file.Error != null || file.Keys?.Contains(name!) != true)
                        DisplayDiagnostic(MissingResourceKey, symbol,
                            $"Resource '{name}' is missing or invalid in '{file.Path}'. {file.Error}");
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
            { Error(symbol, "Inspection roots must be accessible, non-generic and boxable types."); return; }
            roots.Add(Get(symbol));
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
            context.ReportDiagnostic(Diagnostic.Create(Unsupported,
                symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None, message));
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
            string? elementFormat = null, string? keyFormat = null)
        {
            if (!IsRepresentable(type))
            {
                Error(type, "Inspection requires accessible boxable closed types with at most 128 type components.");
                return new Node(compilation.GetSpecialType(SpecialType.System_Object),true,nodes.Count,null,null,null);
            }
            atomic = atomic || Attr(type, "InspectionAtomic") != null;
            var existing = nodes.FirstOrDefault(n => n.Atomic == atomic &&
                n.ValueFormat == valueFormat && n.ElementFormat == elementFormat && n.KeyFormat == keyFormat &&
                SymbolEqualityComparer.Default.Equals(n.Type, type));
            if (existing != null) return existing;
            if (nodes.Count >= MaxGeneratedShapes)
            {
                Error(type, "Inspection schema exceeds 4096 distinct generated shapes.");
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
        {
            atomic = atomic || Attr(type, "InspectionAtomic") != null;
            if (atomic || KnownScalar(type)) return true;
            type = Unwrap(type);
            if (IsFlags(type)) return false;
            if (Interface(type, "IReadOnlyCollection", 1) != null || Interface(type, "IReadOnlyDictionary", 2) != null)
                return false;
            // Transitional compatibility with the current generator's struct fallback;
            // removed when structural field/property descriptors are implemented.
            return type.IsValueType && type.TypeKind == TypeKind.Struct && !(type is INamedTypeSymbol n && n.IsRecord);
        }

        private Node PropertyNode(IPropertySymbol p)
        {
            bool atomic = Attr(p, "InspectionAtomic") != null || Attr(p.Type, "InspectionAtomic") != null;
            var map = atomic ? null : Interface(p.Type, "IReadOnlyDictionary", 2);
            var set = atomic ? null : Interface(p.Type, "IReadOnlySet", 1);
            var collection = atomic ? null : Interface(p.Type, "IReadOnlyCollection", 1);
            var priority = atomic ? null : Interface(p.Type,"IValuePriorityQueue",2,"ValueCollections");
            ITypeSymbol? elementType = priority?.TypeArguments[0] ?? map?.TypeArguments[1] ?? set?.TypeArguments[0] ?? collection?.TypeArguments[0];
            ITypeSymbol? keyType = priority?.TypeArguments[1] ?? map?.TypeArguments[0] ?? set?.TypeArguments[0];
            if (keyType == null && elementType is INamedTypeSymbol item)
            {
                var keys = Properties(item).Where(x => Attr(x, "InspectionKey") != null).ToArray();
                if (keys.Length == 1) keyType = keys[0].Type;
            }

            string?[] formats = new string?[3];
            var display = p.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() ==
                "System.ComponentModel.DataAnnotations.DisplayFormatAttribute");
            if (display != null)
            {
                if (!ScalarShape(p.Type, atomic)) FormatError(p, "DisplayFormat applies only to a Scalar property.");
                else
                {
                    var format = display.NamedArguments.FirstOrDefault(x => x.Key == "DataFormatString").Value.Value as string;
                    var nullText = display.NamedArguments.FirstOrDefault(x => x.Key == "NullDisplayText").Value.Value as string;
                    if (format != null)
                    {
                        try { _ = string.Format(System.Globalization.CultureInfo.InvariantCulture, format, new object()); }
                        catch (FormatException) { FormatError(p, "DataFormatString must be a valid composite format with argument index 0."); }
                    }
                    if (format != null || nullText != null)
                        formats[0] = $"static (value,culture) => value is null ? {(nullText == null ? "null" : Q(nullText))} : {(format == null ? "null" : "global::System.String.Format(culture," + Q(format) + ",value)")}";
                }
            }
            foreach (var attr in p.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() == Prefix + "InspectionFormatterAttribute"))
            {
                var target = attr.NamedArguments.FirstOrDefault(x => x.Key == "Target").Value.Value;
                int slot = target is int i ? i : 0;
                if (slot < 0 || slot > 2) { FormatError(p, "Unknown InspectionFormatTarget."); continue; }
                var type = slot == 0 ? p.Type : slot == 1 ? elementType : keyType;
                if (type == null || (slot != 2 || priority != null) && !ScalarShape(type, slot == 0 && atomic))
                { FormatError(p, "Formatter target must exist and be a scalar value (or a key). Use InspectionAtomic for a scalar property."); continue; }
                if (formats[slot] != null)
                { FormatError(p, "Only one formatter is allowed per target; DisplayFormat and InspectionFormatter cannot conflict."); continue; }
                var formatter = attr.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol;
                var contract = compilation.GetTypeByMetadataName(Prefix + "IInspectionFormatter`1");
                if (formatter == null || contract == null || formatter.IsUnboundGenericType || formatter.IsAbstract || formatter.IsStatic || formatter.TypeKind == TypeKind.Interface ||
                    !compilation.IsSymbolAccessibleWithin(formatter, compilation.Assembly) ||
                    !formatter.AllInterfaces.Any(x => SymbolEqualityComparer.Default.Equals(x, contract.Construct(type))))
                { FormatError(p, "Formatter must implement accessible IInspectionFormatter<T> for the exact target type."); continue; }
                string formatterName = formatter.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                string typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                formats[slot] = $"static (value,culture) => InspectionRuntime.FormatValue<{formatterName},{typeName}>(value,culture)";
            }
            return Get(p.Type, atomic, formats[0], formats[1], formats[2]);
        }

        private void FormatError(IPropertySymbol p, string message) => DisplayDiagnostic(InvalidFormat, p, message);

        private static string Q(string value) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true);
        private static string Prop(IPropertySymbol p) => "@" + p.Name;

        private static List<IPropertySymbol> Properties(INamedTypeSymbol type)
        {
            var result = new List<IPropertySymbol>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var current = type; current != null; current = current.BaseType)
                foreach (var p in current.GetMembers().OfType<IPropertySymbol>())
                    if (!p.IsStatic && !p.IsIndexer &&
                        p.GetMethod?.DeclaredAccessibility == Accessibility.Public &&
                        names.Add(p.Name) && Attr(p, "InspectionIgnore") == null)
                        result.Add(p);
            return result;
        }

        private static INamedTypeSymbol? Interface(ITypeSymbol type, string name, int arity, string ns = "System.Collections.Generic")
        {
            if (type is INamedTypeSymbol named && Match(named)) return named;
            return type.AllInterfaces.FirstOrDefault(Match);
            bool Match(INamedTypeSymbol t) =>
                t.Name == name && t.Arity == arity &&
                t.ContainingNamespace.ToDisplayString() == ns;
        }

        public void Emit()
        {
            for (var i = 0; i < nodes.Count && !hasUnsupported; i++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                Generate(nodes[i]);
            }
            // Unsupported schemas already have an actionable SI001 error.
            // Do not generate invalid or partially expanded C#.
            if (hasUnsupported) return;
            var source = new StringBuilder();
            source.AppendLine("// <auto-generated/>");
            source.AppendLine("#nullable disable");
            source.AppendLine("using System;");
            source.AppendLine("using System.Collections.Generic;");
            source.AppendLine("using System.Collections.Immutable;");
            source.AppendLine("using ValueCollections;");
            source.AppendLine("namespace StructuralInspection;");
            source.AppendLine("internal static class GeneratedInspectionExtensions {");
            foreach (var n in roots)
            {
                source.AppendLine($"public static ValueTree Inspect(this {n.Name} value) => {n.I}(value);");
                source.AppendLine($"public static IEnumerable<Change> Diff(this {n.Name} before, {n.Name} after) => {n.D}(before, after, ValueStack<PathSegment>.Empty);");
                source.AppendLine($"public static ValueTree Inspect(this {n.Name} value, InspectionOptions options) => options is null || options == InspectionOptions.Empty ? {n.I}(value) : ConfiguredSchemas.{n.S}.Inspect(value,options);");
                source.AppendLine($"public static IEnumerable<Change> Diff(this {n.Name} before, {n.Name} after, InspectionOptions options) => options is null || options == InspectionOptions.Empty ? {n.D}(before,after,ValueStack<PathSegment>.Empty) : ConfiguredSchemas.{n.S}.Diff(before,after,options);");
            }
            source.AppendLine("private static class ConfiguredSchemas {");
            foreach(var n in nodes)
                source.AppendLine($"internal static readonly GeneratedSchema<{n.Name}> {n.S} = {n.SchemaExpression ?? $"GeneratedSchema<{n.Name}>.Unavailable()"};");
            source.AppendLine("}");
            source.Append(body).AppendLine("}");
            context.AddSource("StructuralInspection.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        // Same classification as the scalar branch of Generate. Do not use
        // record equality or collection equality as a structural diff pre-pass.
        private static bool DirectScalar(Node n)
            => n.ValueFormat != null || n.Atomic || KnownScalar(n.Type);

        private static string TypeName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        private void Generate(Node n)
        {
            var t = n.Type;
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
                n.SchemaExpression=$"GeneratedShapes.Nullable<{inner.Name}>(static () => {inner.S})";
                StartInspect(n);
                body.AppendLine($"return v.HasValue ? {inner.I}(v.Value) : Scalar.Create(v); }}");
                StartDiff(n);
                body.AppendLine($"if (a.HasValue && b.HasValue) {{ foreach (var change in {inner.D}(a.Value, b.Value, p)) yield return change; }} else if (a.HasValue != b.HasValue) yield return new global::StructuralInspection.Modified(p, {n.I}(a), {n.I}(b)); }}");
                return;
            }

            var multi = Interface(t, "IValueMultiMap", 2, "ValueCollections");
            if (multi != null)
            {
                var mapType=Interface(t,"IReadOnlyDictionary",2)!;
                var value=Get(mapType.TypeArguments[1]);
                var formatter=EnumFormatter(multi.TypeArguments[0]);
                n.SchemaExpression=$"GeneratedShapes.MultiMap<{n.Name},{TypeName(multi.TypeArguments[0])},{TypeName(multi.TypeArguments[1])}>(static v => v,static () => {value.S},{formatter},{n.KeyFormat ?? "null"})";
                StartInspect(n);
                body.AppendLine($"return InspectionRuntime.InspectMultiMap(v,{value.I},{formatter},{n.KeyFormat ?? "null"}); }}");
                StartDiff(n);
                body.AppendLine($"foreach(var change in InspectionRuntime.DiffMultiMap(a,b,p,{value.I},{value.D},{formatter},{n.KeyFormat ?? "null"})) yield return change; }}");
                return;
            }
            var priority = Interface(t,"IValuePriorityQueue",2,"ValueCollections");
            if (priority != null)
            {
                var element=Get(priority.TypeArguments[0],valueFormat:n.ElementFormat);
                var rank=Get(priority.TypeArguments[1],valueFormat:n.KeyFormat);
                var scalarElement=ScalarShape(element.Type,element.Atomic)||element.ValueFormat!=null?"true":"false";
                var scalarRank=ScalarShape(rank.Type,rank.Atomic)||rank.ValueFormat!=null?"true":"false";
                n.SchemaExpression=$"GeneratedShapes.PriorityQueue<{n.Name},{element.Name},{rank.Name}>(static v => v,static () => {element.S},static () => {rank.S})";
                StartInspect(n);
                body.AppendLine($"return InspectionRuntime.InspectPriorityQueue(v,{element.I},{rank.I},{scalarElement},{scalarRank}); }}");
                StartDiff(n);
                body.AppendLine($"foreach(var change in InspectionRuntime.DiffPriorityQueue(a,b,p,{element.I},{rank.I},{element.D},{rank.D},{scalarElement},{scalarRank})) yield return change; }}");
                return;
            }

            var map = Interface(t, "IReadOnlyDictionary", 2);
            if (map != null)
            {
                var value = Get(map.TypeArguments[1], valueFormat: n.ElementFormat);
                var formatter=EnumFormatter(map.TypeArguments[0]);
                var scalar=ScalarShape(value.Type,value.Atomic) || value.ValueFormat != null ? "true" : "false";
                n.SchemaExpression=$"GeneratedShapes.Map<{n.Name},{TypeName(map.TypeArguments[0])},{value.Name}>(static v => v,static () => {value.S},{formatter},{n.KeyFormat ?? "null"})";
                StartInspect(n);
                body.AppendLine($"return InspectionRuntime.InspectMap(v,{value.I},{scalar},{formatter},{n.KeyFormat ?? "null"}); }}");
                StartDiff(n);
                body.AppendLine($"foreach(var change in InspectionRuntime.DiffMap(a,b,p,{value.I},{value.D},{scalar},{formatter},{n.KeyFormat ?? "null"})) yield return change; }}");
                return;
            }

            var set = Interface(t, "IReadOnlySet", 1);
            if (set != null)
            {
                var item = Get(set.TypeArguments[0], valueFormat: n.ElementFormat);
                var formatter=EnumFormatter(set.TypeArguments[0]);
                var scalar=ScalarShape(item.Type,item.Atomic) || item.ValueFormat != null ? "true" : "false";
                n.SchemaExpression=$"GeneratedShapes.Set<{n.Name},{item.Name}>(static v => v,static () => {item.S},{formatter},{n.KeyFormat ?? "null"})";
                StartInspect(n);
                body.AppendLine($"return InspectionRuntime.InspectSet(v,{item.I},{scalar},{formatter},{n.KeyFormat ?? "null"}); }}");
                StartDiff(n);
                body.AppendLine($"foreach(var change in InspectionRuntime.DiffSet(a,b,p,{item.I},{item.D},{scalar},{formatter},{n.KeyFormat ?? "null"})) yield return change; }}");
                return;
            }

            var collection = Interface(t, "IReadOnlyCollection", 1);
            if (collection != null)
            {
                var item = Get(collection.TypeArguments[0], valueFormat: n.ElementFormat);
                var keys = item.Type is INamedTypeSymbol named ? Properties(named).Where(p => Attr(p, "InspectionKey") != null).ToArray() : Array.Empty<IPropertySymbol>();
                if (keys.Length > 1) Error(item.Type, "Exactly one InspectionKey property is allowed.");
                if (keys.Length == 1)
                {
                    n.SchemaExpression=$"GeneratedShapes.KeyedSequence<{n.Name},{item.Name},{TypeName(keys[0].Type)}>(static v => v,static () => {item.S},static x => x.{Prop(keys[0])},{EnumFormatter(keys[0].Type)},{n.KeyFormat ?? "null"})";
                    Keyed(n, "x => x." + Prop(keys[0]), item.I, item.D, keys[0].Type);
                }
                else
                {
                    n.SchemaExpression=$"GeneratedShapes.Sequence<{n.Name},{item.Name}>(static v => v,static () => {item.S})";
                    StartInspect(n);
                    var scalar=ScalarShape(item.Type,item.Atomic) || item.ValueFormat != null ? "true" : "false";
                    var direct=DirectScalar(item) ? "true" : "false";
                    body.AppendLine($"return InspectionRuntime.InspectCollection(v,{item.I},{scalar}); }}");
                    // Return the deferred runtime iterator directly. Null and
                    // reference checks do not inspect a snapshot or invoke getters.
                    body.AppendLine($"private static IEnumerable<Change> {n.D}({n.Name} a,{n.Name} b,ValueStack<PathSegment> p) {{");
                    if (n.Type.IsReferenceType)
                    {
                        body.AppendLine("if (ReferenceEquals(a,b)) return Array.Empty<Change>();");
                        body.AppendLine($"if (a is null || b is null) return InspectionRuntime.DiffNullable(a,b,p,{n.I});");
                    }
                    body.AppendLine($"return InspectionRuntime.DiffCollection(a,b,p,{item.I},{item.D},{scalar},{direct}); }}");
                }
                return;
            }

            if (t is INamedTypeSymbol record && record.IsRecord)
            {
                if (record.IsReferenceType && !record.IsSealed)
                    Error(record, "Record classes must be sealed or InspectionAtomic: " + record);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var members = new List<(IPropertySymbol Property, string Id, string Expression, Node Node)>();
                foreach (var p in Properties(record))
                {
                    var idAttribute = Attr(p, "InspectionId");
                    var id = idAttribute == null ? p.Name :
                        idAttribute.ConstructorArguments.FirstOrDefault().Value as string;
                    if (string.IsNullOrWhiteSpace(id) || !ids.Add(id!))
                    { Error(p, "Inspection member IDs must be nonempty and unique within a record."); continue; }
                    members.Add((p, id!, MemberExpression(p, id!), PropertyNode(p)));
                }
                var descriptors = members.Select(m => $"GeneratedMember<{n.Name}>.Create<{m.Node.Name}>({m.Expression}, static value => value.{Prop(m.Property)}, static () => {m.Node.S})").ToList();
                // Ignored properties are not part of the default generated graph.
                // Retain supported scalar getters so Include can restore them.
                foreach(var p in record.GetMembers().OfType<IPropertySymbol>())
                {
                    if(p.IsStatic || p.IsIndexer || p.GetMethod?.DeclaredAccessibility != Accessibility.Public ||
                        Attr(p,"InspectionIgnore") == null || !IsRepresentable(p.Type)) continue;
                    var valueType=p.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    var id=Attr(p,"InspectionId")?.ConstructorArguments.FirstOrDefault().Value as string ?? p.Name;
                    if(string.IsNullOrWhiteSpace(id)) continue;
                    var declaring=p.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    var name=$"new Member({Q(id)}, {Q(p.Name)}, typeof({declaring}))";
                    var simple=KnownScalar(p.Type) && Attr(p,"InspectionFormatter")==null &&
                        !p.GetAttributes().Any(x=>x.AttributeClass?.ToDisplayString()=="System.ComponentModel.DataAnnotations.DisplayFormatAttribute" ||
                            x.AttributeClass?.ToDisplayString()=="System.ComponentModel.DataAnnotations.DisplayAttribute");
                    var schema=simple?$"GeneratedSchema<{valueType}>.Scalar(static v => Scalar.Create(v))":
                        $"GeneratedSchema<{valueType}>.Unavailable()";
                    descriptors.Add($"GeneratedMember<{n.Name}>.Create<{valueType}>({name}, static value => value.{Prop(p)}, static () => {schema}, ignored:true)");
                }
                n.SchemaExpression=$"GeneratedSchema<{n.Name}>.Object({string.Join(",",descriptors)})";
                StartInspect(n);
                body.AppendLine($"var items = ImmutableArray.CreateBuilder<NamedValue>({members.Count});");
                foreach (var m in members)
                    body.AppendLine($"items.Add(new NamedValue({m.Expression}, {m.Node.I}(v.{Prop(m.Property)})));");
                body.AppendLine("return new Group(GroupKind.Object, items.MoveToImmutable().ToValueArray()); }");
                StartDiff(n);
                foreach (var m in members.OrderBy(m => m.Id, StringComparer.Ordinal))
                {
                    var prop = Prop(m.Property);
                    if (DirectScalar(m.Node))
                    {
                        // Evaluate getters once, allocate a path and tree only on a difference.
                        body.AppendLine($"{{ var x = a.{prop}; var y = b.{prop}; if (!EqualityComparer<{m.Node.Name}>.Default.Equals(x,y)) yield return new global::StructuralInspection.Modified(p.Push({m.Expression}),{m.Node.I}(x),{m.Node.I}(y)); }}");
                    }
                    else if (m.Node.Type.IsReferenceType)
                        body.AppendLine($"{{ var x=a.{prop}; var y=b.{prop}; if (!ReferenceEquals(x,y)) foreach (var change in {m.Node.D}(x,y,p.Push({m.Expression}))) yield return change; }}");
                    else
                        body.AppendLine($"foreach (var change in {m.Node.D}(a.{prop}, b.{prop}, p.Push({m.Expression}))) yield return change;");
                }
                body.AppendLine("yield break; }");
                return;
            }

            if (t.IsValueType && t.TypeKind == TypeKind.Struct) { Scalar(n); return; }
            Error(t, "Unsupported structural type; use a sealed record, IReadOnlyCollection, or InspectionAtomic: " + t);
            Scalar(n);
        }

        private void StartInspect(Node n)
        {
            body.AppendLine($"private static ValueTree {n.I}({n.Name} v) {{");
            if (n.Type.IsReferenceType) body.AppendLine("if (v is null) return Scalar.Create(v);");
        }

        private void StartDiff(Node n)
        {
            body.AppendLine($"private static IEnumerable<Change> {n.D}({n.Name} a, {n.Name} b, ValueStack<PathSegment> p) {{");
            if (n.Type.IsReferenceType)
            {
                body.AppendLine("if (ReferenceEquals(a,b)) yield break;");
                body.AppendLine($"if (a is null || b is null) {{ yield return new global::StructuralInspection.Modified(p,{n.I}(a),{n.I}(b)); yield break; }}");
            }
        }

        private void Flags(Node n, INamedTypeSymbol type)
        {
            var formatter = EnumFormatter(type);
            var fromBits = FlagFromBits(type);
            n.SchemaExpression=$"GeneratedShapes.Flags<{n.Name}>({n.I},{n.D})";
            body.AppendLine($"private static ValueTree {n.I}({n.Name} v) => InspectionRuntime.InspectFlags<{n.Name}>({FlagBits(type, "v")}, {fromBits}, {formatter});");
            body.AppendLine($"private static IEnumerable<Change> {n.D}({n.Name} a, {n.Name} b, ValueStack<PathSegment> p) => InspectionRuntime.DiffFlags<{n.Name}>({FlagBits(type, "a")}, {FlagBits(type, "b")}, p, {fromBits}, {formatter});");
        }

        private void Scalar(Node n)
        {
            n.SchemaExpression = $"GeneratedSchema<{n.Name}>.Scalar({n.I})";
            if (n.ValueFormat != null)
            {
                var standard = EnumFormatter(Unwrap(n.Type));
                body.AppendLine($"private static ValueTree {n.I}({n.Name} v) => InspectionRuntime.InspectScalar(v,{n.ValueFormat},{standard});");
                body.AppendLine($"private static IEnumerable<Change> {n.D}({n.Name} a, {n.Name} b, ValueStack<PathSegment> p) {{ if (!EqualityComparer<{n.Name}>.Default.Equals(a,b)) yield return new global::StructuralInspection.Modified(p,{n.I}(a),{n.I}(b)); }}");
                return;
            }
            var enumType = n.Type is INamedTypeSymbol nullable &&
                nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                ? nullable.TypeArguments[0] : n.Type;
            if (enumType.TypeKind == TypeKind.Enum)
            {
                var formatter = EnumFormatter(enumType);
                body.AppendLine($"private static ValueTree {n.I}({n.Name} v) => " +
                    (formatter == "null" ? "Scalar.Create(v);" : $"InspectionRuntime.InspectScalar(v, null, {formatter});"));
                body.AppendLine($"private static IEnumerable<Change> {n.D}({n.Name} a, {n.Name} b, ValueStack<PathSegment> p) {{ if (!EqualityComparer<{n.Name}>.Default.Equals(a,b)) yield return new global::StructuralInspection.Modified(p,{n.I}(a),{n.I}(b)); }}");
                return;
            }
            body.AppendLine($"private static ValueTree {n.I}({n.Name} v) => Scalar.Create(v);");
            body.AppendLine($"private static IEnumerable<Change> {n.D}({n.Name} a, {n.Name} b, ValueStack<PathSegment> p) => InspectionRuntime.DiffScalar(a,b,p);");
        }

        private void Keyed(Node n, string key, string inspect, string diff, ITypeSymbol keyType)
        {
            var formatter = EnumFormatter(keyType);
            StartInspect(n);
            body.AppendLine($"return InspectionRuntime.InspectKeyedSequence(v,{key},{inspect},{formatter},{n.KeyFormat ?? "null"}); }}");
            StartDiff(n);
            body.AppendLine($"foreach (var change in InspectionRuntime.DiffKeyedSequence(a,b,{key},p,{inspect},{diff},{formatter},{n.KeyFormat ?? "null"})) yield return change; }}");
        }
    }
}
