using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace StructuralInspection.Generator;

public sealed partial class InspectionGenerator
{
    private sealed partial class Emitter
    {
        private const string Library = "global::StructuralInspection.";

        private static string DeclaredType(ISymbol member) => MemberType(member).ToDisplayString(
            SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
                SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));

        private static string MemberPath(ISymbol member) => "m:" + FieldPathEncoding.Encode(
            Attr(member, "InspectionId")?.ConstructorArguments[0].Value as string ?? member.Name);

        private static string LocalId(ISymbol member, string prefix = "") =>
            Attr(member, "FieldId")?.ConstructorArguments[0].Value as string ?? "auto:" + prefix + MemberPath(member);

        private static bool WantsTypedFields(AttributeData catalog) =>
            catalog.NamedArguments.Any(p => p.Key == "TypedFields" && p.Value.Value is true);

        private static ISymbol[] Columns(List<(ISymbol Member, Node Shape)> fields) =>
            fields.Where(f => (f.Shape.Underlying ?? f.Shape).IsScalar).Select(f => f.Member).ToArray();

        private void EmitTypedFields(StringBuilder code, Node node, string catalog)
        {
            var root = (INamedTypeSymbol)node.Type;
            if (node.Fields is not { } members)
            {
                Error(root, "Typed fields require an object root. Fix: omit TypedFields or use a containing model.");
                return;
            }
            bool Conflicts(INamedTypeSymbol type) =>
                type.GetMembers("Fields").Length != 0 ||
                (!SymbolEqualityComparer.Default.Equals(type, root) &&
                    Attr(type, "GenerateFieldCatalog") is { } inherited && WantsTypedFields(inherited));
            bool conflict = root.Name == "Fields" ||
                (root.TypeKind == TypeKind.Interface && root.AllInterfaces.Any(Conflicts));
            for (var type = root; type != null && !conflict; type = type.BaseType)
                conflict = Conflicts(type);
            if (conflict)
            {
                Error(root, "Typed fields require an available nested name 'Fields'. Fix: rename the member or omit TypedFields.");
                return;
            }

            code.AppendLine("/// <summary>型付きの項目定義です。繰り返しごとに対象を指定します。</summary>");
            code.AppendLine("public static class Fields {");
            // Reserve implementation names without reserving any user's member names.
            var names = new HashSet<string>(nodes.Where(n => n.Fields != null)
                .SelectMany(n => n.Fields!).Select(f => f.Member.Name), StringComparer.Ordinal);
            string Unique(string name)
            {
                while (!names.Add(name)) name += "_";
                return name;
            }
            var ownerField = Unique("__owner");
            var ownerAccess = Unique("__scope");
            var pathField = Unique("__path");
            var instance = Unique("__instance");
            // Share only acyclic object subtrees outside a row scope. A list's
            // column types must still identify the exact list at compile time.
            var heights = new Dictionary<Node, int>();
            var incoming = new HashSet<Node>();
            var repeated = new HashSet<Node>();
            var shared = new Dictionary<(Node, string), string>();
            // Only this catalog may influence the names of its public nested types.
            var sharedNames = new HashSet<string>(members.Select(m => m.Member.Name), StringComparer.Ordinal);
            var definitions = new StringBuilder();
            var prefixField = Unique("__prefix");
            var active = new HashSet<Node> { node };
            int Height(Node current, int level)
            {
                if (heights.TryGetValue(current, out var height)) return height;
                if (current.Fields == null || level > MaxTypeComponents) return 0;
                context.CancellationToken.ThrowIfCancellationRequested();
                heights.Add(current, 0); // Visiting a node on this path marks a cycle.
                height = 1;
                foreach (var (_, shape) in current.Fields)
                {
                    var child = shape.Underlying ?? shape;
                    if (child.IsScalar) continue;
                    if (!incoming.Add(child)) repeated.Add(child);
                    int depth = Height(child, level + 1);
                    if (depth == 0) height = 0;
                    else if (height != 0) height = Math.Max(height, depth + 1);
                }
                return heights[current] = height;
            }
            Height(node, 1);
            int expanded = 0;
            EmitObject(code, members, "", "Fields", node.Name + ".Fields", null, null);
            code.Append(definitions);
            code.AppendLine("}");

            // A group keeps the selected path. Each list appends one selector before
            // exposing its children. Reuse cached column definitions across selections.
            void EmitObject(StringBuilder code, List<(ISymbol Member, Node Shape)> fields, string prefix, string owner,
                string container, string? scope, string? selected, bool relative = false)
            {
                // Reused CLR types form a graph. Bound the expanded tree independently
                // of the number of distinct schema nodes and stop before parsing it.
                if (hasUnsupported) return;
                if (active.Count > MaxTypeComponents || ++expanded > MaxGeneratedShapes)
                {
                    Error(root, "Typed fields exceed the safe expansion limit. Fix: split the model into smaller catalogs or define a smaller view.");
                    return;
                }
                var columns = Columns(fields);
                if (selected == null)
                    EmitColumns(code, fields, columns, catalog, prefix, scope, owner == "Fields",
                        relative ? prefixField : null);
                else
                {
                    foreach (var column in columns)
                    {
                        code.AppendLine("/// <summary>指定した要素の項目を選びます。</summary>");
                        code.AppendLine($"public {Library}FieldSelection {Prop(column)} => {Library}FieldSelection.From({selected}.{Prop(column)}, {pathField});");
                    }
                }

                foreach (var (member, shape) in fields)
                {
                    if (hasUnsupported) return;
                    context.CancellationToken.ThrowIfCancellationRequested();
                    var list = shape.Element == null ? null : Interface(MemberType(member), "IReadOnlyList", 1);
                    if (list != null && scope != null && selected == null) continue;
                    var child = list == null ? shape : shape.Element!;
                    child = child.Underlying ?? child;
                    if (child.Fields is not { } children || !active.Add(child)) continue;
                    try
                    {
                        // Runtime schemas share nullable reference annotations. Preserve
                        // the declared annotations of each use of a generic model.
                        var key = shape.Key;
                        var declared = Unwrap(list == null ? MemberType(member) : list.TypeArguments[0]);
                        if (declared is INamedTypeSymbol named &&
                            !SymbolEqualityComparer.IncludeNullability.Equals(named, child.Type))
                        {
                            var actual = Members(named).ToDictionary(m => m.Name, StringComparer.Ordinal);
                            children = children.Select(f => (actual[f.Member.Name], f.Shape)).ToList();
                            if (key != null) key = actual[key.Name];
                        }
                        string name = member.Name + (list == null && selected != null ? "Selection" : "Scope");
                        while (name == owner || fields.Any(f => f.Member.Name == name) ||
                            children.Any(f => f.Member.Name == name)) name += "_";
                        // Qualify the enclosing scope: Rows.All().Rows may itself declare RowsScope.
                        var qualified = container + "." + name;
                        var property = Prop(member);
                        var path = prefix + MemberPath(member) + "/";
                        var modifier = owner == "Fields" ? "static " : "";
                        if (scope == null && list == null && (relative || repeated.Contains(child)) &&
                            heights.TryGetValue(child, out var height) && height > 0)
                        {
                            if (active.Count - 1 + height > MaxTypeComponents)
                            {
                                Error(root, "Typed fields exceed the safe expansion limit. Fix: split the model into smaller catalogs or define a smaller view.");
                                return;
                            }
                            // Each declared nullability gets its own typed signature.
                            var identity = (child, DeclaredType(member));
                            if (!shared.TryGetValue(identity, out var sharedName))
                            {
                                sharedName = "Shared" + child.Type.Name + "Fields";
                                while (children.Any(m => m.Member.Name == sharedName) || !sharedNames.Add(sharedName))
                                    sharedName += "_";
                                shared.Add(identity, sharedName);
                                var group = new StringBuilder();
                                group.AppendLine("/// <summary>複数の経路で使うグループの型付き項目です。</summary>");
                                group.AppendLine($"public sealed class {sharedName} {{");
                                group.AppendLine($"private readonly string {prefixField};");
                                group.AppendLine($"internal {sharedName}(string prefix) => {prefixField} = prefix;");
                                EmitObject(group, children, "", sharedName, sharedName, null, null, true);
                                group.AppendLine("}");
                                definitions.Append(group);
                            }
                            var type = node.Name + ".Fields." + sharedName;
                            if (relative)
                            {
                                var slot = Unique("__child" + names.Count);
                                code.AppendLine($"private {type}? {slot};");
                                code.AppendLine("/// <summary>配下の項目をたどります。</summary>");
                                code.AppendLine($"public {type} {property} => global::System.Threading.Volatile.Read(ref {slot}) ??");
                                code.AppendLine($"    global::System.Threading.Interlocked.CompareExchange(ref {slot}, new {type}({prefixField} + {Q(path)}), null) ?? {slot}!;");
                            }
                            else
                            {
                                var holder = Unique("__holder" + names.Count);
                                code.AppendLine($"private static class {holder} {{ internal static readonly {type} Value = new({Q("auto:" + path)}); }}");
                                code.AppendLine("/// <summary>配下の項目をたどります。</summary>");
                                code.AppendLine($"public {modifier}{type} {property} => {holder}.Value;");
                            }
                            continue;
                        }
                        if (list != null && children.Any(f => f.Member.Name is "Reference" or "All" or "Where" or "WhereDisplayValue" ||
                            f.Member.Name == (key is null ? "ByIndex" : "ByKey")))
                        {
                            Error(member, "Typed fields would collide with a generated list helper. Fix: rename the conflicting member or omit TypedFields.");
                            continue;
                        }
                        code.AppendLine("/// <summary>配下の項目をたどります。</summary>");
                        var accessor = selected == null ? $"=> {name}.{instance};" : $"=> new({ownerAccess}, {pathField});";
                        code.AppendLine($"public {modifier}{name} {property} {accessor}");
                        code.AppendLine("/// <summary>このグループの型付き項目です。</summary>");
                        code.AppendLine($"public sealed class {name} {{");
                        if (selected == null)
                        {
                            // Each generated scope owns its singleton. Initializing a
                            // parent never constructs all its descendants and siblings.
                            code.AppendLine($"internal static readonly {name} {instance} = new();");
                            code.AppendLine($"internal {name}() {{ }}");
                        }
                        else EmitContext(name, scope!, list == null);
                        if (list == null)
                            EmitObject(code, children, path, name, qualified, scope, selected == null ? null : selected + "." + property);
                        else
                        {
                            code.AppendLine("/// <summary>一覧の参照です。</summary>");
                            code.AppendLine($"public {Library}FieldReference Reference {{ get; }} = new(new({Q(catalog)}), new({Q(LocalId(member, prefix))}));");
                            EmitObject(code, children, path + "e/", name, qualified, qualified, null);
                            var element = "Element";
                            while (children.Any(f => f.Member.Name == element)) element += "_";
                            EmitSelectors(code, qualified, key, element, selected != null ? pathField : null);
                            code.AppendLine("/// <summary>対象を指定した要素です。</summary>");
                            code.AppendLine($"public readonly struct {element} {{");
                            EmitContext(element, qualified, true);
                            EmitObject(code, children, path + "e/", element, qualified + "." + element, qualified, ownerAccess);
                            code.AppendLine("}");
                        }
                        code.AppendLine("}");
                    }
                    finally { active.Remove(child); }
                }
            }

            void EmitContext(string type, string scope, bool keepScope)
            {
                var array = Library + "ElementSelector[]";
                code.AppendLine($"private readonly {array} {pathField};");
                if (keepScope)
                {
                    code.AppendLine($"private readonly {scope}? {ownerField};");
                    code.AppendLine($"private {scope} {ownerAccess} => {ownerField} ?? throw new global::System.InvalidOperationException();");
                }
                code.AppendLine($"internal {type}({scope} scope, {array} path) {{");
                if (keepScope) code.AppendLine($"{ownerField} = scope;");
                code.AppendLine($"{pathField} = path; }}");
            }
        }

        // One generic publication helper per scope, no per-column type or factory delegate.
        private static void EmitColumns(StringBuilder code, List<(ISymbol Member, Node Shape)> members,
            ISymbol[] columns, string catalog, string prefix, string? scope, bool root, string? prefixField)
        {
            if (columns.Length == 0) return;
            string Token(string value) => Library + (scope is null
                ? $"ScalarField<{value}>" : $"FieldColumn<{scope}, {value}>");
            var names = new HashSet<string>(members.Select(m => m.Member.Name), StringComparer.Ordinal);
            int slot = 0;
            string PrivateName()
            {
                string name;
                do name = "__si" + slot++; while (name == scope || !names.Add(name));
                return name;
            }
            var cache = PrivateName();
            var token = Token("TValue");
            code.AppendLine($"private static {token} {cache}<TValue>(ref {token}? slot, string id) =>");
            code.AppendLine("    global::System.Threading.Volatile.Read(ref slot) ??");
            code.AppendLine($"    global::System.Threading.Interlocked.CompareExchange(ref slot, new {token}(new(new({Q(catalog)}), new(id))), null) ?? slot!;");
            foreach (var column in columns)
            {
                string type = Token(DeclaredType(column));
                string field = PrivateName();
                code.AppendLine($"private {(prefixField == null ? "static " : "")}{type}? {field};");
                code.AppendLine("/// <summary>宣言型で選択・書式設定できる項目です。</summary>");
                string modifier = root ? "static " : "";
                string id = Q(LocalId(column, prefix));
                if (prefixField != null && Attr(column, "FieldId") == null)
                    id = prefixField + " + " + Q(MemberPath(column));
                string read = prefixField == null ? "" : $"global::System.Threading.Volatile.Read(ref {field}) ?? ";
                code.AppendLine($"public {modifier}{type} {Prop(column)} => {read}{cache}(ref {field}, {id});");
            }
        }

        private static void EmitSelectors(StringBuilder code, string scope, ISymbol? key, string element, string? pathField)
        {
            void Selector(string description, string signature, string call)
            {
                code.AppendLine($"/// <summary>{description}</summary>");
                var prefix = pathField == null ? "" : $".. {pathField}, ";
                code.AppendLine($"public {element} {signature} => new(this, [{prefix}{Library}ElementSelector.{call}]);");
            }

            Selector("全行を選びます。", "All()", "All(Reference)");
            if (key is null) Selector("元の位置で選びます。", "ByIndex(int index)", "ByIndex(Reference, index)");
            else Selector("宣言したキーで選びます。", $"ByKey({DeclaredType(key)} key)", "ByKey(Reference, key)");
            string column = $"{Library}FieldColumn<{scope}, TValue> column";
            string reference = "(column ?? throw new global::System.ArgumentNullException(nameof(column))).Reference";
            Selector("列の元値で絞り込みます。", $"Where<TValue>({column}, global::System.Func<TValue, bool> predicate)",
                $"Where(Reference, {reference}, predicate)");
            Selector("書式設定後の表示値で絞り込みます。",
                $"WhereDisplayValue<TValue>({column}, {Library}PresentationContext context, global::System.Func<string, bool> predicate, {Library}PresentationConfiguration? presentation = null)",
                $"WhereDisplayValue(Reference, {reference}, context, predicate, presentation)");
        }
    }
}
