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
        // The two shapes differ only in what a row selector returns.
        private void EmitTrialFields(StringBuilder code, INamedTypeSymbol root, string catalog)
        {
            var symbols = ((CSharpParseOptions)compilation.SyntaxTrees.First().Options).PreprocessorSymbolNames;
            if (!symbols.Contains("SI_TYPED_FIELDS")) return;
            bool bound = symbols.Contains("SI_BOUND_ROWS");
            const string si = "global::StructuralInspection.";
            string Type(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
                .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));
            string Path(ISymbol member) => "m:" + Uri.EscapeDataString(
                Attr(member, "InspectionId")?.ConstructorArguments[0].Value as string ?? member.Name);
            string Reference(ISymbol member, string path)
            {
                var id = Attr(member, "FieldId")?.ConstructorArguments[0].Value as string ?? "auto:" + path;
                return $"new {si}FieldReference(new({Q(catalog)}),new({Q(id)}))";
            }
            bool Scalar(ISymbol member) => Attr(member, "InspectionStructural") is null &&
                ScalarShape(MemberType(member), Attr(member, "InspectionAtomic") != null);
            void Column(ISymbol member, string prefix, string modifier)
            {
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
                var row = bound ? "Selection" : si + "RepeatBinding";
                code.AppendLine($"public static {scope} {Prop(member)} {{ get; }} = new();");
                code.AppendLine($"public sealed class {scope} {{ internal {scope}() {{ }}");
                code.AppendLine($"public {si}FieldReference Reference {{ get; }} = {Reference(member,Path(member))};");
                foreach (var column in columns) Column(column, Path(member) + "/e/", "");

                void Selector(string signature, string call)
                {
                    string binding = si + "RepeatBinding." + call;
                    code.AppendLine($"public {row} {signature} => " + (bound ? $"new({binding});" : binding + ";"));
                }

                Selector("All()", "All(Reference)");
                if (key is null) Selector("ByIndex(int index)", "ByIndex(Reference,index)");
                else Selector($"ByKey({Type(MemberType(key))} key)", "ByKey(Reference,key)");
                Selector("Where<T>(global::TypedSpike.TypedField<T> field, global::System.Func<T,bool> test)",
                    "Where(Reference,field.Reference,test)");
                Selector($"WhereDisplayValue<T>(global::TypedSpike.TypedField<T> field,{si}PresentationContext context,global::System.Func<string,bool> test,{si}PresentationConfiguration? display=null)",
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
