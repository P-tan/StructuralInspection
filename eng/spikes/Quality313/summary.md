# Stryker targeted audit

Wall time: 755.78s
Statuses: {"CompileError": 853, "Ignored": 3198, "Killed": 99, "Survived": 5, "Timeout": 9}
Killed / executable: 99/113 (87.61%)

| Status | File | Location | Mutation |
|---|---|---|---|---|
| Timeout | InspectionComparison.cs | 22:15 | Negate expression: !(b<before.Children.Count\|\|a<after.Children.Count) |
| Timeout | InspectionComparison.cs | 22:40 | Equality mutation: a<=after.Children.Count |
| Timeout | InspectionComparison.cs | 24:16 | Negate expression: !(a==after.Children.Count\|\|b<before.Children.Count&&before.OriginalPosition(b)<after.OriginalPosition(a)) |
| Timeout | InspectionComparison.cs | 24:16 | Equality mutation: a!=after.Children.Count |
| Timeout | InspectionComparison.cs | 25:17 | Statement mutation: ; |
| Timeout | InspectionComparison.cs | 25:30 | PostIncrementExpression to PostDecrementExpression mutation: b-- |
| Timeout | InspectionComparison.cs | 27:17 | Statement mutation: ; |
| Timeout | InspectionComparison.cs | 27:33 | PostIncrementExpression to PostDecrementExpression mutation: a-- |
| Timeout | InspectionComparison.cs | 28:18 | Statement mutation: ; |
| Survived | KeyedIndex.cs | 62:21 | Conditional (false) mutation: (false?i :items.TryGetValue(key,out var entry)?entry.Position:-1) |
| Survived | KeyedIndex.cs | 67:29 | Equality mutation: j<=i |
| Survived | KeyedIndex.cs | 72:16 | Equality mutation: old<=previous |
| Survived | KeyedIndex.cs | 75:23 | Conditional (false) mutation: (false?[]:new int[order.Count-matched]) |
| Survived | ProjectionEngine.cs | 236:33 | Equality mutation: position <= maximum |

## Per-file status counts

| File | Killed | Survived | NoCoverage | Timeout | CompileError | Ignored | Other |
|---|---:|---:|---:|---:|---:|---:|---:|
| src/StructuralInspection/CatalogKeyCodec.cs | 0 | 0 | 0 | 0 | 3 | 84 | 0 |
| src/StructuralInspection/CatalogPlan.cs | 0 | 0 | 0 | 0 | 279 | 709 | 0 |
| src/StructuralInspection/CatalogValueContract.cs | 0 | 0 | 0 | 0 | 1 | 20 | 0 |
| src/StructuralInspection/CatalogVariantDescriptor.cs | 0 | 0 | 0 | 0 | 5 | 28 | 0 |
| src/StructuralInspection/FieldCatalog.cs | 0 | 0 | 0 | 0 | 5 | 51 | 0 |
| src/StructuralInspection/FieldFormat.cs | 0 | 0 | 0 | 0 | 2 | 31 | 0 |
| src/StructuralInspection/FieldOrigin.cs | 0 | 0 | 0 | 0 | 2 | 19 | 0 |
| src/StructuralInspection/FieldPathEncoding.cs | 0 | 0 | 0 | 0 | 4 | 34 | 0 |
| src/StructuralInspection/FieldSelection.cs | 0 | 0 | 0 | 0 | 12 | 54 | 0 |
| src/StructuralInspection/GeneratedSchema.cs | 0 | 0 | 0 | 0 | 32 | 131 | 0 |
| src/StructuralInspection/GeneratedSchemaFactory.cs | 0 | 0 | 0 | 0 | 10 | 47 | 0 |
| src/StructuralInspection/InspectionConfiguration.cs | 0 | 0 | 0 | 0 | 18 | 90 | 0 |
| src/StructuralInspection/InspectionIdentity.cs | 0 | 0 | 0 | 0 | 5 | 68 | 0 |
| src/StructuralInspection/InspectionRuntime.V3.cs | 0 | 0 | 0 | 0 | 3 | 53 | 0 |
| src/StructuralInspection/KnownScalarTypes.cs | 0 | 0 | 0 | 0 | 1 | 53 | 0 |
| src/StructuralInspection/MarkdownCellEncoding.cs | 0 | 0 | 0 | 0 | 8 | 68 | 0 |
| src/StructuralInspection/PreparedFieldSelection.cs | 0 | 0 | 0 | 0 | 18 | 44 | 0 |
| src/StructuralInspection/ProjectionPresentation.cs | 0 | 0 | 0 | 0 | 15 | 55 | 0 |
| src/StructuralInspection/ReflectionCollections.cs | 0 | 0 | 0 | 0 | 14 | 26 | 0 |
| src/StructuralInspection/ReflectionInspection.cs | 0 | 0 | 0 | 0 | 15 | 193 | 0 |
| src/StructuralInspection/ReflectionPresentation.cs | 0 | 0 | 0 | 0 | 13 | 146 | 0 |
| src/StructuralInspection/ReflectionSchema.cs | 0 | 0 | 0 | 0 | 13 | 87 | 0 |
| src/StructuralInspection/RenderCell.cs | 0 | 0 | 0 | 0 | 4 | 27 | 0 |
| src/StructuralInspection/RenderEventSummary.cs | 0 | 0 | 0 | 0 | 4 | 13 | 0 |
| src/StructuralInspection/RenderPaths.cs | 0 | 0 | 0 | 0 | 5 | 31 | 0 |
| src/StructuralInspection/RenderSubtreeFilter.cs | 0 | 0 | 0 | 0 | 15 | 34 | 0 |
| src/StructuralInspection/ReportValue.cs | 0 | 0 | 0 | 0 | 2 | 6 | 0 |
| src/StructuralInspection/ResourceKeyPattern.cs | 0 | 0 | 0 | 0 | 2 | 40 | 0 |
| src/StructuralInspection/TableRenderer.cs | 0 | 0 | 0 | 0 | 17 | 159 | 0 |
| src/StructuralInspection/TypedValuePlane.cs | 0 | 0 | 0 | 0 | 11 | 103 | 0 |
| src/StructuralInspection/V3/Comparison.cs | 14 | 0 | 0 | 0 | 27 | 48 | 0 |
| src/StructuralInspection/V3/InspectionComparison.cs | 27 | 0 | 0 | 9 | 153 | 3 | 0 |
| src/StructuralInspection/V3/KeyedIndex.cs | 35 | 4 | 0 | 0 | 8 | 52 | 0 |
| src/StructuralInspection/V3/ProjectionEngine.cs | 23 | 1 | 0 | 0 | 127 | 50 | 0 |
