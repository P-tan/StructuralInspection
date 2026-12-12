using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace StructuralInspection.Generator;

public sealed partial class InspectionGenerator
{
    private sealed partial class Emitter
    {
        // Spike only. The trial opts in via DefineConstants and supplies TypedSpike.TypedField<T>.
        // Scoped mode also requires a marker on each participating catalog root.
        private void EmitTrialFields(StringBuilder code, INamedTypeSymbol root, string catalog)
        {
            var symbols = ((CSharpParseOptions)compilation.SyntaxTrees.First().Options).PreprocessorSymbolNames;
            if (!symbols.Contains("SI_TYPED_FIELDS")) return;
            bool bound = symbols.Contains("SI_BOUND_ROWS");
            bool scoped = symbols.Contains("SI_SCOPED_ROWS");
            if (scoped && !root.GetAttributes().Any(a =>
                a.AttributeClass?.ToDisplayString() == "TypedSpike.GenerateTypedFieldsAttribute")) return;
            if (scoped && (root.Name == "Fields" || root.GetMembers("Fields").Length > 0))
            {
                Error(root, "Typed fields require an available nested name 'Fields'.");
                return;
            }
            const string si = "global::StructuralInspection.";
            string Type(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
            string Path(ISymbol member) => "m:" + Uri.EscapeDataString(
                Attr(member, "InspectionId")?.ConstructorArguments[0].Value as string ?? member.Name);
            string Id(ISymbol member, string path) => Attr(member, "FieldId")?.ConstructorArguments[0].Value as string ?? "auto:" + path;
            string Reference(ISymbol member, string path)
            {
                var id = Id(member, path);
                return $"new {si}FieldReference(new({Q(catalog)}),new({Q(id)}))";
            }
            bool Scalar(ISymbol member) => Attr(member, "InspectionStructural") is null &&
                ScalarShape(MemberType(member), Attr(member, "InspectionAtomic") != null);
            int nextSlot = 0;
            void Column(ISymbol member, string prefix, string modifier, string? scope = null)
            {
                if (scoped)
                {
                    var value = Type(MemberType(member));
                    var token = scope is null ? $"TypedField<{value}>" : $"TypedColumn<{scope},{value}>";
                    string slot;
                    do slot = "__si" + nextSlot++;
                    while (member.ContainingType.GetMembers(slot).Length != 0);
                    code.AppendLine($"private {modifier}global::TypedSpike.{token} {slot} = null!;");
                    code.AppendLine($"public {modifier}global::TypedSpike.{token} {Prop(member)} => global::TypedSpike.Cache.Get(ref {slot},{Q(catalog)},{Q(Id(member,prefix+Path(member)))});");
                    return;
                }
                code.AppendLine($"public {modifier}global::TypedSpike.TypedField<{Type(MemberType(member))}> {Prop(member)} {{ get; }} = new({Reference(member,prefix + Path(member))});");
            }

            code.AppendLine("public static class Fields {");
            foreach (var member in Members(root).Where(m => Attr(m, "InspectionIgnore") is null))
            {
                if (Scalar(member))
                {
                    Column(member, "", "static ");
                    continue;
                }
                // No synthetic navigation for unknown, nested or dynamic shapes.
                if (Interface(MemberType(member), "IReadOnlyList", 1)?.TypeArguments[0] is not INamedTypeSymbol item ||
                    ScalarShape(item)) continue;
                // [InspectionIgnore] can hide a value while [InspectionKey] still identifies the row.
                var members = Members(item);
                var columns = members.Where(m => Attr(m, "InspectionIgnore") is null && Scalar(m)).ToArray();
                var key = members.SingleOrDefault(c => Attr(c, "InspectionKey") != null);
                var scope = Prop(member) + "Scope";
                if (scoped && (root.GetMembers(member.Name + "Scope").Length != 0 ||
                    columns.Any(c => c.Name == member.Name + "Scope" || c.Name is "Reference" or "All" or
                        "Where" or "WhereDisplayValue" || c.Name == (key is null ? "ByIndex" : "ByKey"))))
                {
                    Error(member, "Typed fields would collide with a generated row helper.");
                    continue;
                }
                var row = scoped ? $"global::TypedSpike.Row<{scope}>" : bound ? "Selection" : si + "RepeatBinding";
                code.AppendLine($"public static {scope} {Prop(member)} {{ get; }} = new();");
                code.AppendLine($"public sealed class {scope} {{ internal {scope}() {{ }}");
                code.AppendLine($"public {si}FieldReference Reference {{ get; }} = {Reference(member,Path(member))};");
                foreach (var column in columns) Column(column, Path(member) + "/e/", "", scope);

                void Selector(string signature, string call)
                {
                    string binding = si + "RepeatBinding." + call;
                    code.AppendLine($"public {row} {signature} => " + (bound || scoped ? $"new({binding});" : binding + ";"));
                }

                Selector("All()", "All(Reference)");
                if (key is null) Selector("ByIndex(int index)", "ByIndex(Reference,index)");
                else Selector($"ByKey({Type(MemberType(key))} key)", "ByKey(Reference,key)");
                var fieldType = scoped ? $"global::TypedSpike.TypedColumn<{scope},T>" : "global::TypedSpike.TypedField<T>";
                Selector($"Where<T>({fieldType} field, global::System.Func<T,bool> test)",
                    "Where(Reference,field.Reference,test)");
                Selector($"WhereDisplayValue<T>({fieldType} field,{si}PresentationContext context,global::System.Func<string,bool> test,{si}PresentationConfiguration? display=null)",
                    "WhereDisplayValue(Reference,field.Reference,context,test,display)");
                if (bound)
                {
                    code.AppendLine("public sealed class Selection {");
                    code.AppendLine($"internal Selection({si}RepeatBinding binding) => Binding = binding;");
                    code.AppendLine($"public {si}RepeatBinding Binding {{ get; }}");
                    foreach (var column in columns)
                        code.AppendLine($"public {si}FieldSelection {Prop(column)} => Fields.{Prop(member)}.{Prop(column)}.Select(Binding);");
                    code.AppendLine("}");
                }
                code.AppendLine("}");
            }
            code.AppendLine("}");
        }
    }
}
