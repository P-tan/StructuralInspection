using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var roots = context.SyntaxProvider.ForAttributeWithMetadataName(
            Prefix + "GenerateInspectionAttribute", static (_, _) => true,
            static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol).Collect();

        context.RegisterSourceOutput(roots, static (ctx, symbols) =>
        {
            if (symbols.IsDefaultOrEmpty) return;
            var emitter = new Emitter(ctx);
            foreach (var symbol in symbols.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                         .OrderBy(s => s.ToDisplayString(), StringComparer.Ordinal))
                emitter.AddRoot(symbol);
            emitter.Emit();
        });
    }

    private sealed class Node
    {
        public Node(ITypeSymbol type, bool atomic, int id)
        { Type = type; Atomic = atomic; Id = id; }
        public readonly ITypeSymbol Type;
        public readonly bool Atomic;
        public readonly int Id;
        public string Name => Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        public string I => "Inspect_" + Id;
        public string D => "Diff_" + Id;
    }

    private sealed class Emitter
    {
        private readonly SourceProductionContext context;
        private readonly List<Node> nodes = new();
        private readonly List<Node> roots = new();
        private readonly StringBuilder body = new();

        public Emitter(SourceProductionContext context) => this.context = context;

        public void AddRoot(INamedTypeSymbol symbol)
        {
            if (symbol.IsGenericType || !IsAccessible(symbol))
            { Error(symbol, "Inspection roots must be accessible non-generic types: " + symbol); return; }
            roots.Add(Get(symbol));
        }

        private static bool IsAccessible(INamedTypeSymbol symbol)
        {
            for (var t = symbol; t != null; t = t.ContainingType)
                if (t.DeclaredAccessibility != Accessibility.Public &&
                    t.DeclaredAccessibility != Accessibility.Internal) return false;
            return true;
        }

        private void Error(ISymbol symbol, string message)
            => context.ReportDiagnostic(Diagnostic.Create(Unsupported,
                symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None, message));

        private static AttributeData? Attr(ISymbol symbol, string shortName)
            => symbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass?.ToDisplayString() == Prefix + shortName + "Attribute");

        private Node Get(ITypeSymbol type, bool atomic = false)
        {
            atomic = atomic || Attr(type, "InspectionAtomic") != null;
            var existing = nodes.FirstOrDefault(n => n.Atomic == atomic &&
                SymbolEqualityComparer.Default.Equals(n.Type, type));
            if (existing != null) return existing;
            var node = new Node(type, atomic, nodes.Count);
            nodes.Add(node);
            return node;
        }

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

        private static INamedTypeSymbol? Interface(ITypeSymbol type, string name, int arity)
        {
            if (type is INamedTypeSymbol named && Match(named)) return named;
            return type.AllInterfaces.FirstOrDefault(Match);
            bool Match(INamedTypeSymbol t) =>
                t.Name == name && t.Arity == arity &&
                t.ContainingNamespace.ToDisplayString() == "System.Collections.Generic";
        }

        public void Emit()
        {
            for (var i = 0; i < nodes.Count; i++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                Generate(nodes[i]);
            }
            var source = new StringBuilder();
            source.AppendLine("// <auto-generated/>");
            source.AppendLine("#nullable disable");
            source.AppendLine("using System;");
            source.AppendLine("using System.Collections.Generic;");
            source.AppendLine("using System.Collections.Immutable;");
            source.AppendLine("namespace StructuralInspection;");
            source.AppendLine("internal static class GeneratedInspectionExtensions {");
            foreach (var n in roots)
            {
                source.AppendLine($"public static ValueTree Inspect(this {n.Name} value) => {n.I}(value);");
                source.AppendLine($"public static ImmutableArray<Change> Diff(this {n.Name} before, {n.Name} after) {{ var c = new List<Change>(); {n.D}(before, after, ImmutableStack<PathSegment>.Empty, c); return ImmutableArray.CreateRange(c); }}");
            }
            source.Append(body).AppendLine("}");
            context.AddSource("StructuralInspection.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }

        private void Generate(Node n)
        {
            var t = n.Type;
            if (n.Atomic || t.TypeKind == TypeKind.Enum ||
                t.SpecialType != SpecialType.None && t.SpecialType != SpecialType.System_Object ||
                t.ToDisplayString() is "System.Guid" or "System.DateTimeOffset" or "System.TimeSpan" or "System.DateOnly" or "System.TimeOnly")
            { Scalar(n); return; }

            if (t is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                var inner = Get(nullable.TypeArguments[0]);
                StartInspect(n);
                body.AppendLine($"return v.HasValue ? {inner.I}(v.Value) : new Scalar(null); }}");
                StartDiff(n);
                body.AppendLine($"if (a.HasValue && b.HasValue) {inner.D}(a.Value, b.Value, p, c); else if (a.HasValue != b.HasValue) c.Add(new Change(ChangeKind.Modified, p, {n.I}(a), {n.I}(b))); }}");
                return;
            }

            var map = Interface(t, "IReadOnlyDictionary", 2);
            if (map != null)
            {
                var value = Get(map.TypeArguments[1]);
                Keyed(n, "x => x.Key", $"x => {value.I}(x.Value)",
                    $"(x,y,q,l) => {value.D}(x.Value,y.Value,q,l)", "Map", false);
                return;
            }

            var set = Interface(t, "IReadOnlySet", 1);
            if (set != null)
            {
                var item = Get(set.TypeArguments[0]);
                Keyed(n, "x => x", item.I, item.D, "Set", false);
                return;
            }

            var collection = Interface(t, "IReadOnlyCollection", 1);
            if (collection != null)
            {
                var item = Get(collection.TypeArguments[0]);
                var keys = item.Type is INamedTypeSymbol named ? Properties(named).Where(p => Attr(p, "InspectionKey") != null).ToArray() : Array.Empty<IPropertySymbol>();
                if (keys.Length > 1) Error(item.Type, "Exactly one InspectionKey property is allowed.");
                if (keys.Length == 1)
                    Keyed(n, "x => x." + Prop(keys[0]), item.I, item.D, "Sequence", true);
                else
                {
                    StartInspect(n);
                    body.AppendLine($"return InspectionRuntime.InspectSequence(v, {item.I}); }}");
                    StartDiff(n);
                    body.AppendLine($"InspectionRuntime.DiffSequence(a,b,p,c,{item.I},{item.D}); }}");
                }
                return;
            }

            if (t is INamedTypeSymbol record && record.IsRecord)
            {
                if (record.IsReferenceType && !record.IsSealed)
                    Error(record, "Record classes must be sealed or InspectionAtomic: " + record);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var members = new List<(IPropertySymbol Property, string Id, Node Node)>();
                foreach (var p in Properties(record))
                {
                    var id = Attr(p, "InspectionId")?.ConstructorArguments.FirstOrDefault().Value as string
                        ?? p.ContainingType.ToDisplayString() + "." + p.Name;
                    if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) Error(p, "Inspection member IDs must be nonempty and unique within a record.");
                    members.Add((p, id, Get(p.Type, Attr(p, "InspectionAtomic") != null)));
                }
                StartInspect(n);
                body.AppendLine("var items = ImmutableArray.CreateBuilder<NamedValue>();");
                foreach (var m in members)
                    body.AppendLine($"items.Add(new NamedValue(new Member({Q(m.Id)}), {m.Node.I}(v.{Prop(m.Property)})));");
                body.AppendLine("return new Group(GroupKind.Record, items.ToImmutable()); }");
                StartDiff(n);
                foreach (var m in members)
                {
                    var prop = Prop(m.Property);
                    body.AppendLine($"{m.Node.D}(a.{prop}, b.{prop}, p.Push(new Member({Q(m.Id)})), c);");
                }
                body.AppendLine("}");
                return;
            }

            if (t.IsValueType && t.TypeKind == TypeKind.Struct) { Scalar(n); return; }
            Error(t, "Unsupported structural type; use a sealed record, IReadOnlyCollection, or InspectionAtomic: " + t);
            Scalar(n);
        }

        private void StartInspect(Node n)
        {
            body.AppendLine($"private static ValueTree {n.I}({n.Name} v) {{");
            if (n.Type.IsReferenceType) body.AppendLine("if (v is null) return new Scalar(null);");
        }

        private void StartDiff(Node n)
        {
            body.AppendLine($"private static void {n.D}({n.Name} a, {n.Name} b, ImmutableStack<PathSegment> p, List<Change> c) {{");
            if (n.Type.IsReferenceType)
            {
                body.AppendLine("if (ReferenceEquals(a,b)) return;");
                body.AppendLine($"if (a is null || b is null) {{ c.Add(new Change(ChangeKind.Modified,p,{n.I}(a),{n.I}(b))); return; }}");
            }
        }

        private void Scalar(Node n)
        {
            body.AppendLine($"private static ValueTree {n.I}({n.Name} v) => new Scalar(v);");
            body.AppendLine($"private static void {n.D}({n.Name} a, {n.Name} b, ImmutableStack<PathSegment> p, List<Change> c) => InspectionRuntime.DiffScalar(a,b,p,c);");
        }

        private void Keyed(Node n, string key, string inspect, string diff, string kind, bool ordered)
        {
            StartInspect(n);
            body.AppendLine($"return InspectionRuntime.InspectKeyed(v,{key},{inspect},GroupKind.{kind}); }}");
            StartDiff(n);
            body.AppendLine($"InspectionRuntime.DiffKeyed(a,b,{key},p,c,{inspect},{diff},{(ordered ? "true" : "false")}); }}");
        }
    }
}
