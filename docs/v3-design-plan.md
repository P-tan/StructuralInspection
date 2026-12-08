# v3 設計検証・実装計画

**状態：設計候補。承認済み要件の正本は [v3 要件仕様](v3-requirements.md)。** 本書は仕様の変更を意味しない。

## 1. 設計候補と検証ゲート

### 比較基盤

- InspectionPath: 親参照永続構造を第一候補とし、Append/Parent/Count/LastSegment O(1)、root-first O(d) 時間・一時領域、leaf-first O(d) 時間/O(1) 補助領域を目標とする。ValueStack・ハッシュ遅延/先行を比較。実測後に選ぶ。
- nested record: net10のabstract record/private ctor/internal abstract memberとnet11のclosed recordを候補とし、具象外部派生防止、recordのコピーコンストラクター、両TFM公開面・コンパイラ・Native AOTを検証。構築詳細は確定しない。
- 共通比較カーネル: 型付きカーソル、ジェネリックモード、遅延実体化。Diffは変更行のみ消費、比較表示は左右情報も取得。全ノードを中間イベント化しない。PR #97は既定ComparerのScalar配列に限定した試作。既存の直接配列Diffを基準にAny/全列挙/実体化を比較し、結果・割り当て・時間・逆アセンブル/コードサイズを検証。キー付き・Map/Set・独自Comparer・順序・ポリシー境界・生成経路へ段階的に拡張。カーネル全体の二重化は避け、必要時に局所特殊化。現行高速経路を計測前に切り替えない。
- 生成用Runtimeの名前空間（StructuralInspection.Generated等）、EditorBrowsable、公開API最小化は実装制約と合わせて検証。

### 比較表示・Projection

- 候補: Comparison（左右スナップショット、元Change、元照合情報を保持）と、単一/比較表示のProjection入口。表示設定のみの変更では比較を繰り返さない。直接Diffの短絡を維持。Change列単独から元情報を推測しない。Comparisonを必ず事前に全ツリー化するかは検証対象。
- 型・宣言メンバー単位の共有descriptor（宣言型、宣言ID、属性既定、書式）。Generator静的生成、Reflectionキャッシュ候補。グループ/要素も含め必要情報を持つ。メタデータは比較等価性から除外。元Getterの再評価は行わない方式を優先。InspectionIgnoreで収集していない値、構造化表示キー、保持コストを検証する。
- 単一表示と比較表示で共通の変換規則、出力ツリーは比較ツリーと分離。ProjectionNode.Scalar/Group、ComparisonProjectionNode（左右の出力ノード、左右Origin、整列子、関連Change、構造境界）、ProjectionOrigin（元Path/元Node/Node・MapKey・MapEntry等の役割）は候補。単一/比較出力の共通化度、保持メモリ、子のアクセス方式は計測後に確定。
- 元の有効キー比較器・実Pathで左右照合してから構造を変換する。照合ID+人工役割による対応付けを候補。左右形状が異なる境界では独立部分木を保持し、表示上の片側欠損を元Added/Removedとしない。Before/Afterの表示順選択、反対側のみの要素の配置を検証。
- 変換の軸別設定を正規化する。候補の優先順位: 元Path > 宣言メンバー > 型 > 属性 > 既定。Ignore、静的Order、子の変換/Flatten、AsList/AsEntries、位置確定。FlattenのOrderは子ブロックを維持、同順位/未指定は元順を維持（指定優先候補）。Object中間GroupのObject親への昇格を初期候補とし、対象の制約・衝突・エラー、空Group、左右に異なる変換を適用する場合を検証。属性順依存は不可。AsListとAsEntriesの形状軸の競合、人工ノードへの再適用、rootの扱いを確定。Flatten名は文字列ではなく構成要素として保持しPresentationで合成。
- 元Change単位の可視性（Visible/PartiallyVisible/Hidden）候補。空Group、Reordered、PolicyChanges、Flattenで消えるGroup自身のイベントも失わない。Changes-onlyは必要祖先を保持。外部LINQでの独自抽出は自動追跡の対象外候補。表示位置の再採番・非表示検出の責務境界を検証。

### 公開API・Presentation

以下は説明用の候補。公開契約ではない。

```csharp
var snapshot = model.Inspect();
var projection = snapshot.Project();
var comparison = before.Inspect().Compare(after.Inspect());
var full = comparison.Project();
var changed = comparison.ProjectChanges();
```

- ProjectionOptions/PresentationOptionsを分離し、For<T>/Member/At(InspectionPath)、属性一括/個別無効化・軸別上書き。ProjectionOrder、ProjectionAsEntries、PresentationKey、PresentationKeyModeなどの名称・適用対象・詳細優先順位は検証後確定。既存のProjectionIgnore/Flatten/AsListを維持。
- 元の比較キー・元位置・投影後位置・最終描画行番号は独立。元メンバーを表示キーに利用し、ProjectionIgnoreされた値も参照。構造キーの書式・null・順序なしGroup・左右代表ラベルを検証。複合キー書式、Value/Element/Keyの書式指定、標準Display/DisplayFormat、Culture/UICulture、ローカライズ、衝突通知を維持。
- GetDisplayName/GetDisplayValue/ScalarChangeDisplay相当のオンデマンドAPIを候補。書式のみの変更に再Projectionを不要にできる設計を検証。自動フォールバックによる衝突解消は行わない。
- 先行/遅延/共有/キャッシュの選択は内部実装。固定的な遅延View・汎用Tree LINQ・公開cursorは必須でない。並行共有、再列挙、例外、保持寿命の公開契約を確定する。

## 2. 実行順序

依存関係と進捗の正本はGitHub Issues。以下の順を採用し、独立なテスト・ドキュメントは並行可能とする。

1. 要件のコミット、Issue整理（この文書）。
2. 比較カーネルのスパイクと.NET 10/11モデル閉包・パス評価の技術検証。必要なベンチマーク・採否基準を設定。
3. InspectionNode/PathSegment/InspectionPath/Change、比較設定、Generator/Reflection/直接Diffの移行。Traversalを実装。既存テストを移行し差分同等性を検証。
4. 比較結果と表示に必要な情報を分析し、Compare/Projection/Presentationの内部設計をR01–R12で検証。公開APIを導出・レビュー。要件の変更は承認が必要。重要な公開契約以外の内部最適化は実測に基づき実施。
5. 比較表示、Projection、Presentation、用途別設定を実装し、S01–S17とR01–R12を統合検証。
6. XML docを実装と同時に維持し最終全API検証（#91）、パッケージに対応するAgent Skill（#92）、README/使用例/移行ガイドを同期。
7. 両TFM・CI・パッケージ・AOT・比較性能・形式検証・API監査を通過し、v3.0.0リリースの明示承認を得る。公開前はalpha/rc等のCI Artifactのみ。

## 3. 検証・完了判定

正当性は時間測定とは分離する。独立参照モデル・有限ドメイン・固定seed PBT・回帰・必要な形式検証、ミューテーション費用対効果を検討。共通カーネルと既存比較の結果一致、キー表記・実Path・比較ポリシー・null/欠損/非表示・追加削除・空Group・順序・全表示/変更のみ・名前衝突・設定上書き・再表示でGetter/Comparer再実行なしを検証する。性能はv2.0.0の実パッケージまたは現在の高速カーネルを基準に、変更なし/先頭/末尾/全件、キー付き、幅/深さ、部分/全/反復走査、割り当て/保持メモリ、生成コードサイズを比較する。CI runnerの時間測定はノイズを含むため、再現測定の条件を明示し、許容閾値は採用前に決める。

実装、CI、計測が未確認の項目を完了扱いにしない。安定版発行は別途明示承認。
