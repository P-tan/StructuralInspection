# カバレッジ（製品・Generator）

| Assembly | Line | Branch |
|---|---:|---:|
| StructuralInspection.Generator | 96.0% | 84.0% |
| StructuralInspection | 95.4% | 90.3% |

## 未検証箇所の優先レビュー（上位20ファイル）

| Assembly | File | 未検証分岐（概算） | 未実行行 | 分岐の行番号（先頭12件） |
|---|---|---:|---:|---|
| StructuralInspection.Generator | StructuralInspection.Generator/InspectionGenerator.cs | 102 | 30 | 47, 53, 68, 69, 75, 147, 151, 157, 163, 164, 184, 190 |
| StructuralInspection | StructuralInspection/CatalogPlan.cs | 64 | 19 | 167, 173, 183, 194, 195, 197, 212, 217, 225, 235, 241, 293 |
| StructuralInspection | StructuralInspection/V3/InspectionNode.cs | 37 | 21 | 129, 137, 167, 201, 249, 316, 320, 345, 387, 401, 408, 417 |
| StructuralInspection.Generator | StructuralInspection/KnownScalarTypes.cs | 28 | 0 | 8 |
| StructuralInspection | StructuralInspection/V3/InspectionDebugView.cs | 27 | 14 | 20, 27, 35, 40, 47, 70, 79, 95 |
| StructuralInspection | StructuralInspection/ReflectionInspection.cs | 19 | 19 | 153, 159, 254, 272, 278, 287, 315, 322, 337 |
| StructuralInspection | StructuralInspection/InspectionRuntime.V3.cs | 16 | 12 | 11, 22, 37, 39, 49, 63, 65, 68 |
| StructuralInspection | StructuralInspection/ReflectionPresentation.cs | 16 | 3 | 35, 50, 51, 54, 56, 73, 85, 100, 146 |
| StructuralInspection | StructuralInspection/GeneratedSchema.cs | 13 | 11 | 120, 122, 128, 133, 141, 146, 225, 236, 272, 282 |
| StructuralInspection | StructuralInspection/V3/ProjectionEngine.cs | 13 | 5 | 125, 128, 137, 256, 280, 282, 286, 312 |
| StructuralInspection | StructuralInspection/V3/ProjectionConfiguration.cs | 13 | 2 | 78, 119, 137, 147, 151, 159 |
| StructuralInspection | StructuralInspection/RenderConfiguration.cs | 12 | 8 | 82 |
| StructuralInspection | StructuralInspection/TableRenderer.cs | 12 | 5 | 9, 47, 53, 67, 71, 72, 182 |
| StructuralInspection | StructuralInspection/InspectionIdentity.cs | 12 | 0 | 23, 46, 49, 92, 94, 96 |
| StructuralInspection.Generator | StructuralInspection/FieldPathEncoding.cs | 11 | 1 | 13, 17 |
| StructuralInspection | StructuralInspection/Model.cs | 9 | 7 | 109, 122, 123 |
| StructuralInspection | StructuralInspection/V3/ProjectionTraversal.cs | 9 | 6 | 68, 91, 107, 109, 112, 114, 120 |
| StructuralInspection | StructuralInspection/ProjectionPresentation.cs | 8 | 8 | 117, 130, 132, 133, 134, 136, 154 |
| StructuralInspection | StructuralInspection/V3/InspectionSelector.cs | 8 | 2 | 15, 17, 19, 22 |
| StructuralInspection | StructuralInspection/V3/Change.cs | 7 | 7 | 30, 86, 111, 115, 134 |

Assembly単位の割合はCoberturaの集計値。ファイル別分岐は同一行を集約した概算であり、厳密な分岐数・仕様網羅性ではない。生成コード・コンパイラ生成分岐も含み得る。未検証の意味論を優先してレビューする。
