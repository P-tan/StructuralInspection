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

            code.AppendLine("/// <summary>宣言した単一値と一覧の列を型付きで選びます。</summary>");
            code.AppendLine("public static class Fields {");
            EmitColumns(code, members, Columns(members), catalog, "", null);
            foreach (var (member, shape) in members)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                if (shape.Element is not { } item || (item.Underlying ?? item).Fields is not { } children ||
                    Interface(MemberType(member), "IReadOnlyList", 1) is not { } list) continue;

                var columns = Columns(children);
                if (columns.Length == 0) continue;
                var key = shape.Key;
                // Runtime plans share Row<string> and Row<string?>. The generated C# surface
                // must retain the annotations on each individual declaration.
                if (Unwrap(list.TypeArguments[0]) is INamedTypeSymbol declared &&
                    !SymbolEqualityComparer.IncludeNullability.Equals(declared, (item.Underlying ?? item).Type))
                {
                    var declaredMembers = Members(declared).ToDictionary(m => m.Name, StringComparer.Ordinal);
                    columns = columns.Select(c => declaredMembers[c.Name]).ToArray();
                    if (key != null) key = declaredMembers[key.Name];
                }
                string scope = member.Name + "Scope";
                if (members.Any(m => m.Member.Name == scope) || columns.Any(c =>
                    (c.Name == scope || c.Name is "Reference" or "All" or "Where" or "WhereDisplayValue" ||
                        c.Name == (key is null ? "ByIndex" : "ByKey"))))
                {
                    Error(member, "Typed fields would collide with a generated row helper. Fix: rename the conflicting member or omit TypedFields.");
                    continue;
                }
                code.AppendLine("/// <summary>一覧の列と行指定です。</summary>");
                code.AppendLine($"public static {scope} {Prop(member)} {{ get; }} = new();");
                code.AppendLine("/// <summary>この一覧にだけ適用できる列と行指定を提供します。</summary>");
                code.AppendLine($"public sealed class {scope} {{ internal {scope}() {{ }}");
                code.AppendLine("/// <summary>実行時の View 合成にも使える一覧の参照です。</summary>");
                code.AppendLine($"public {Library}FieldReference Reference {{ get; }} = new(new({Q(catalog)}), new({Q(LocalId(member))}));");
                EmitColumns(code, children, columns, catalog, MemberPath(member) + "/e/", scope);
                EmitSelectors(code, scope, key);
                code.AppendLine("}");
            }
            code.AppendLine("}");
        }

        // One generic publication helper per scope, no per-column type or factory delegate.
        private static void EmitColumns(StringBuilder code, List<(ISymbol Member, Node Shape)> members,
            ISymbol[] columns, string catalog, string prefix, string? scope)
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
                code.AppendLine($"private static {type}? {field};");
                code.AppendLine("/// <summary>宣言型で選択・書式設定できる項目です。</summary>");
                string modifier = scope is null ? "static " : "";
                code.AppendLine($"public {modifier}{type} {Prop(column)} => {cache}(ref {field}, {Q(LocalId(column, prefix))});");
            }
        }

        private static void EmitSelectors(StringBuilder code, string scope, ISymbol? key)
        {
            void Selector(string description, string signature, string call)
            {
                code.AppendLine($"/// <summary>{description}</summary>");
                code.AppendLine($"public {Library}FieldRow<{scope}> {signature} => new({Library}RepeatBinding.{call});");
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
