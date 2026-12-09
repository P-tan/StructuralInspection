# v3 公開API統合レビュー候補（未承認）

2026-12-09。要件正本は v3-requirements.md。以下はレビュー用候補であり、未承認の公開契約を固定しない。

## A. 操作の分離

```csharp
var before = oldMethod.Inspect(inspectionOptions);
var after = newMethod.Inspect(inspectionOptions);
var changes = oldMethod.Diff(newMethod, inspectionOptions); // 遅延・短絡
var comparison = oldMethod.Compare(newMethod, inspectionOptions); // 基本入口
var reused = before.Compare(after); // 取得済みスナップショットを再利用
var reflected = ReflectionInspection.Compare(oldMethod, newMethod, inspectionOptions);
var view = comparison.Project(projectionOptions, changesOnly: true);
var full = comparison.Project(projectionOptions, changesOnly: false);
var single = after.Project(projectionOptions);
```

ユーザー承認（2026-12-09）：Compare の基本入口は oldMethod.Compare(newMethod, inspectionOptions)。Inspect/Diff と並列の利用者向け API とする。取得済みスナップショット同士の Compare と明示的 ReflectionInspection.Compare も提供する。初期内部実装は左右を Inspect してスナップショット比較へ委譲し、将来の直接比較最適化を妨げない。比較は生成/Reflection/スナップショットで同じ意味論。Compare による未変更側の参照保持と直接 Diff の短絡を混同しない。Projection は再比較・Getter再実行を要求しない。評価方式を公開契約に固定しない。

## B. 結果の契約候補

命名方針（2026-12-09 ユーザー承認）：投影された結果型には `Projected`（`ProjectedNode` / `ProjectedComparison`）、投影の操作・設定・補助情報には `Projection`（`ProjectionOptions` / `ProjectionOrigin` / `ProjectionSource` / `ProjectionRole` / `ProjectionShape` / `ProjectionVisibility`）を使用し、一貫させる。公開結果型の詳細は引き続きレビュー対象とする。

- Comparison: sealed class, Before/After: InspectionNode, Changes: InspectionArray<Change>。外部構築なし。内部 AlignmentNode を公開しない。承認済みのCompareエントリーポイントを提供する最小結果型として実装。
- InspectionNode.Project(ProjectionOptions? options = null): ProjectedNode?。Root 除外の場合は null。Comparison.Project(ProjectionOptions? options = null, bool changesOnly = true): ProjectedComparison。左右非対称設定の overload は Before/After の2設定を明示して指定する。
- ProjectedComparison: Before/After: ProjectedNode?、変更ごとの Visibility (Visible/PartiallyVisible/Hidden) と元 Change の読み取り専用列。元 Change は同一インスタンスを保持。表示上の欠損と元データ欠損を区別。
- ProjectedNode: sealed class、外部構築なし、参照同一性。Origin (Node/Path/Index)、Source（左右の元 Node/Path/Index、DirectChange、RelatedChange、IsBoundary）、Role (Node/MapEntry/MapKey)、Shape、Index (投影位置)、Children: IEnumerable<ProjectedNode>。MapEntry/MapKey は合成行であり独立 Change を生成しない。元の同一 Path が複数行に対応してよい。左右で Source を共有し照合する。Name の構成情報や内部ルールは公開しない。子列の列挙・キャッシュ・実体化タイミングを公開契約に固定しない。再列挙で同じ出力内容（参照同一性までは保証しない）、安定した純粋デリゲートによる並行読み取りを保証する候補。
- 元ノード/元 Path/元 Change と出力位置を混同しない。表示ラベルを識別子にしない。合成行の表示値を得るために役割と元ノードを区別する。

## C. 設定の契約候補

InspectionOptions は比較のみ。PresentationOptions と ProjectionOptions は独立した immutable snapshot (CreateBuilder/Build) とする。既存の InspectionOptions.DisplayName/Formatter は廃止し、互換目的の二重 API を残さない。設定は元 Path > 宣言メンバー > 宣言型 > 属性 > 標準。軸別上書き、同一スコープ・軸の競合はエラーを推奨。属性一括無効化・軸別解除を提供する。Builder の具体的な型名は利用シナリオの検証後に決定する。

```csharp
var pb = ProjectionOptions.CreateBuilder();
pb.For<Method>().Member(x => x.InternalId).Include();
pb.For<Method>().Member(x => x.Detector).Flatten(composeName: true, separator: "/");
pb.For<Method>().Member(x => x.Peaks).AsList();
pb.For<Method>().Member(x => x.Parameters).AsEntries();
pb.At(detectorPath).Flatten(false);
var projection = pb.Build();

var sb = PresentationOptions.CreateBuilder();
sb.For<double>().Formatter((v,c) => v.ToString("F3",c));
sb.For<Method>().Member(x => x.Detector).DisplayName("検出器");
sb.For<Method>().Member(x => x.Peaks).Elements<Peak>(); // 要素スコープ候補
sb.For<Method>().Member(x => x.Parameters).Keys<string>().Formatter((v,c) => v);
sb.At(peakValuePath).Formatter<double>((v,c) => v.ToString("R",c));
var presentation = sb.Build();
```

- Projection は Ignore/Include, Flatten/解除, Order/解除, AsList/AsEntries/Original, 表示キーの取得元選択（Identity, 元位置, 投影位置, 直接 Scalar member）を担当。Presentation は取得済みの値と名前を文字列へ変換する。
- 型付き Formatter は値型、要素型、キー型を分離。型スコープの Formatter は宣言型で一致。メンバースコープの Elements/Keys はそのコレクション直下に限定し、祖先から無制限に伝播させない。型検証は該当する元ノードの宣言型で行う候補とし、登録時のコレクションインターフェース探索を要求しない。空コレクションや未使用設定はその時点では検証されない（Native AOT・計算キー対応を優先した内部候補）。At(path) の Formatter<T> は対象の宣言型の一致を検証、同じ元 Path の合成 MapKey と値は別軸。型不一致を暗黙キャストしない。表示設定だけ変更しても再 Inspection 不要。
- 表示名の名前合成は Presentation 時に各元 Path の設定と UICulture で評価。Culture は値・数値/日時、UICulture はリソース。異なる元値の同一表示文字列は通知し自動的に書式変更しない。

## D. Presentation の操作候補

```csharp
var context = PresentationContext.ForCulture(culture);
foreach (var row in view.After!.Children)
{
    string name = row.GetDisplayName(context, presentation);
    string? text = row.GetDisplayValue(context, presentation);
    string? key = row.GetDisplayKey(context, presentation);
}
```

既存の Change も表示できる経路を維持する。Change 単体からは祖先の左右の実キー表記や元 Index 等を復元できないため、完全な左右別設定・由来表示は Compare/Projection 経路を使用する。Scalar の表示衝突は元の Modified を保持し、表示結果から検知可能にする。

## E. 未決定事項と検証

上記の操作/モデル/設定方針をユーザーと合意後、全シグネチャを検証して公開する。特に左右ツリー＋共有Sourceで十分か、行ごとの元Path/位置の扱い、要素/キーのスコープ、Pathの型不一致とnull、静的Order解除、動的規則の競合、表示キー選択は検証する。公開APIは必要なものに限定し、汎用Tree Rewrite・出力シリアライザーは初期範囲外。独立実パッケージ利用例・AOT・両TFM・R01–R12/S01–S17・XML doc・Skill と整合させる。性能の重大退行は別途監査する。

## F. 実パッケージの公開面の棚卸し

[CI 48273860259](https://github.com/P-tan/StructuralInspection/actions/runs/48273860259) の独立ApiAuditで、net10.0/net11.0の公開面534行（公開型66個、アクセサー・暗黙recordメンバー等を含む）が一致した。[公開APIスナップショット候補](v3-public-api-candidate.txt) はその実出力。仕様確定ではなく、レビュー時の具体的な基準とする。

留意点：InspectionArray<T>.GetEnumerator は現在 ImmutableArray<T>.Enumerator を返すため、公開依存はBCL内だが格納実装の変更自由度を制限する。ProjectionSource.HasChanges、ProjectedNode.DirectChange/Value は便宜的な公開メンバー。必要性・意味を確定する。型付きPresentationスコープの基底型から汎用Formatter指定も可能で、対象型の不一致は書式評価時に検出する。キーと値の独立設定は維持する。これらを含め最終APIのレビュー後に固定する。

## G. 公開面の削減（2026-12-09 ユーザー承認）

- ProjectedNode.Value / ProjectionSource.HasChanges をinternal化する。元の値はOrigin.NodeとRoleから取得し、元差分はSource/DirectChangeで参照する。ProjectedNode.DirectChangeは合成行を除外するため維持する。
- 3種類のBuilderの構築入口をCreateBuilderに統一する。ScalarChangeDisplayは読み取り専用の結果recordとし、明示構築・init更新・Deconstructを公開しない。
- 型付きPresentationTypeOptions<T> / PresentationMemberOptions<TValue> / PresentationCollectionScope<T>のFormatterは各型に固定する。型付きスコープから汎用Pathスコープの継承を除去する。型・メンバーはDisplayName/Label/UseDefaultLabel/UseDefaultFormatterを維持し、Pathだけに汎用Formatter<T> / KeyFormatter<T> / UseDefaultKeyFormatterを置く。メンバーのキー設定はKeys<TKey>()。型スコープのFormatterは同じ宣言型の値とキーに適用される既存契約を維持する。直下のElements/Keysの宣言型は評価時に検証する。
- InspectionArray<T>.GetEnumeratorは専用struct Enumeratorを返し、ImmutableArrayの格納形式を公開しない。IReadOnlyList<T>の契約・順序・等価性は維持する。
- 直接Diff利用者向けの既定表示操作、Generatorの別アセンブリ用公開Runtime、既存のrecord等価性は維持する。

FのAPI候補は変更前の履歴。変更後CIの実出力で置換してレビューする。
