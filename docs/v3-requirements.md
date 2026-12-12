# StructuralInspection v3.0.0 要件仕様

v3 の承認時の要件と基本契約の記録です。v4 の利用には[公開範囲](v4-surface.md)と[利用ガイド](usage.md)を参照してください。

v3はv2.0.0を基準に比較意味論・既存機能・品質を維持しながら公開モデルを刷新し、属性中心の構造表示・比較表示を追加する。既存v2互換性のみを目的としたAPI・移行ガイドは残さない（2026-12-09確認）。過去の検証結果は内部の回帰・性能比較の根拠に限定する。v2.0.1用の診断改善（#89/#90）はmainへマージ済みであり、XMLドキュメント（#91）とAgent Skill（#92）はv3に移管する。v2.0.1の単独リリースは本計画に含めない。正式v3公開は品質監査と明示承認後とする。

本書の「要件」「確定契約」を優先し、#93–#95の過去の設計候補と矛盾する場合は本書を優先する。未確定の実装案は[設計検証計画](v3-design-plan.md)で管理する。現行v2の利用契約は[現行設計仕様](design.md)を参照する。要件の変更はユーザー承認を要する。実現困難なAPI候補はまず再設計し、要件を黙って削らない。

## 1. 共通原則・入力契約

- 主対象はimmutableで非循環なドメインデータ。Getter・Comparer・キーセレクターは安定・副作用なし。深いコピーによる可変オブジェクトの変更追跡を主要用途としない。以下の依存分離に伴う変更を除き既存の対応範囲を維持する。循環・深度・不正入力を検証し、未確認の実行時型を自動推測しない。
- 本体のパッケージ名は `StructuralInspection` とし、ValueCollectionsに依存しない。v2利用者との互換性は不要。専用入力（MultiMap、PriorityQueue、暗黙の独自Comparerなど）の外部拡張は後続版の検討事項で、v3.0の必須条件から外す。履歴の比較用テスト・スパイクと製品の配布依存を区別する。
- BCLのシーケンスとして宣言された未知の実装も、要素の比較には宣言型の既定比較を使う。実体の独自Comparerを利用したい場合は明示設定する。Map・Setの意味論や、不正なドメイン消失を拒否する契約は変更しない。
- 結果配列 `InspectionArray<T>` は本体のreadonly structで、IReadOnlyList<T>、Count、インデクサ、列挙に対応する。defaultは空。配列単体のEquals、==、!=、GetHashCodeは順序と要素の既定等価性に従う。利用者向けの構築・変更APIは設けない。
- Source Generatorを基本とし、明示的Reflection経路も維持する。暗黙のReflectionフォールバックなし。生成/設定付き生成/Reflection/スナップショット比較で同じ比較意味論を保証する。Native AOT対応範囲を維持（生成経路。Reflectionに新たな保証はしない）。
- .NET 10 / .NET 11をサポートする。両TFMの公開契約を整合させる。
- Inspectionは比較意味論、Projectionは出力構造、Presentationはラベル・値の書式・カルチャを担当する。表示情報で比較を変更しない。属性による宣言的デフォルトを優先し、動的コードは上書きや属性で表せない用途に絞る。
- Inspectは実体化した不変スナップショットを返す。直接Diffは遅延・短絡し、未変更ノードの構築を強制しない。公開Lazy Inspectionは#96の独立課題。内部の遅延実体化は使用可能。
- 比較カーネルの意味論・型付き比較・キー照合・構造境界・順序検出を共通化する。Diffと比較表示で必要な情報の保持・実体化を切り替え、全要素の共通イベント/ノード化を強制しない。ホットパスは実測に基づいて特殊化できる。
- v3.0では簡素な内部設計と確定要件の完成を優先する（2026-12-09ユーザー承認）。重大な計算量・メモリ・応答性の退行は回避し、性能改善のための将来的な公開API変更を避ける。軽微な性能低下は許容し、公開契約を変えない最適化は後続に延期できる。正当性・短絡・比較意味論・AOT・不変性の要件は維持する。判断基準は[設計検証計画 §0](v3-design-plan.md#0-v30の実装優先方針2026-12-09-ユーザー承認)。

## 2. 確定した比較モデル

以下の宣言は契約の要約であり、生成コード用補助・コンストラクターの完全なシグネチャではない。

### InspectionNode / PathSegment

- 唯一の比較ツリーは抽象record `InspectionNode`。基底に `Segment: PathSegment`、nested sealed record `Scalar` に `Value: object?`、`DeclaredType: Type`、`Group` に `Kind: GroupKind`、`KeyType: Type?`、`Children: InspectionArray<InspectionNode>`。ScalarにはChildrenを設けない。独立したInspectionValue、Data、NamedValue相当のラッパーは不要。
- `PathSegment` はnested sealed record `Root` / `Member` / `Key` / `Index`。Rootは起点専用で、子・通常パス要素には使用しない。Inspectの結果はRootを持つ。Memberは比較用ID、Keyは型付き値・有効キー比較ポリシー（KeyType公開）、Indexは0始まりの位置。表示名と独立。
- GroupKindのObject / Sequence / KeyedSequence / Map / Setの意味論を維持。空Groupも有効ポリシーを保持。キーの型付き等価性・比較ドメイン・ポリシー・一意性を維持する。Setのnull対応など既存の境界を維持する。
- 比較結果の構築は内部に制限し、get-onlyと検証済み構築で不変条件を保持する。別アセンブリの生成コードは専用Runtimeを経由する。具象variantの外部追加を防ぐことを目指す。
- Node.Equals / == / GetHashCodeは自身のSegmentと内容。Scalarは宣言比較型・有効ポリシー・値、GroupはKind・有効ポリシー・子ノードを比較。Object/Map/Setは順序非依存、Sequence/KeyedSequenceは順序依存。内部ContentEqualsは自身のSegmentのみを除く（子のSegmentは含む）。表示メタデータとキャッシュは等価性/ハッシュに含めない。等価なノードはハッシュ一致。Comparer本体や明示ポリシーIDの読み取りは内部化するが、設定API・型付きドメイン・CollectionPolicyChangeによる通知を維持する。

### InspectionPath

不変sealed class、IEquatable<InspectionPath>、IReadOnlyCollection<PathSegment>。Root（空、Count=0）、Count、IsRoot、Parent（rootはnull）、LastSegment（rootはnull）、Append、Concat、StartsWith、RelativeTo、Create(IEnumerable<PathSegment>)、LeafFirst()、値等価演算子。標準列挙はroot-first、インデクサ/独自IInspectionPathなし。RelativeToは祖先でない入力を拒否。Root segment/nullの混入を拒否する。型付きセグメントと比較ポリシーに従って等価性・ハッシュを計算。旧ValueStack公開型や互換ラッパーは残さない。元Pathと出力上の位置・表示パスは別概念。

### Change / Diff

| variant | 固有payload |
|---|---|
| Change.Added | After: InspectionNode, AfterIndex: int? |
| Change.Removed | Before: InspectionNode, BeforeIndex: int? |
| Change.Modified | Before/After: InspectionNode, PolicyChanges: CollectionPolicyChange |
| Change.Reordered | BeforeOrder/AfterOrder: InspectionArray<PathSegment.Key> |

- nested sealed record、基底はPath: InspectionPathのみ。ChangeKind・nullable基底payloadの互換APIは残さない。構築は内部。Diffの戻り値はIEnumerable<Change>（遅延）。
- Pathは単一の比較用論理アドレス。Root差分は空Path、Modified等の末端はAfter、RemovedはBefore。各側payloadの実Segmentを保持。等価なキーの表記差だけで変更を発生させず、実際のModifiedでは左右の表記を保持。祖先を含む左右の実Pathは元ツリーと照合情報から解決する。
- Added/Removedの位置は直接の親に対する順序付きコレクション内の位置。Sequenceは末端Indexから導出可能、KeyedSequenceはキーと別に位置を保持、Object/Map/Setはnull。Modifiedは位置を格納しない。非等価なキー変更はRemoved+Added。Reorderedは残存キー間の相対順序であり、パッチの移動操作ではない。
- スナップショットDiff(this InspectionNode before, InspectionNode after)は両Rootを要求し、不正入力は呼び出し時ArgumentException。任意部分木間のDiffは初期範囲外。Scalar(null)は存在する値であり、欠損と区別。安定入力・互換比較契約で root.Equals(other) と !root.Diff(other).Any() の同値を保証する目標。全比較経路の差分同等性を検証する。

### Traversal

確定した拡張操作：
```csharp
InspectionArray<InspectionNode> GetChildren(this InspectionNode node);
IEnumerable<(InspectionPath Path, InspectionNode Node)> EnumerateNodes(this InspectionNode node);
IEnumerable<(InspectionPath Path, InspectionNode.Scalar Scalar)> EnumerateScalars(this InspectionNode node);
bool TryGetNode(this InspectionNode node, InspectionPath path,
    [NotNullWhen(true)] out InspectionNode? result);
```

Group.Childrenまたは共有空配列を返す。任意部分木からの相対Path（起点は空）で、起点自身を含む深さ優先先行順、既存子順、遅延列挙。空GroupはNodesのみ、Scalar(null)は存在する。TryGetNodeは元の有効キー比較ポリシーを使用する。共有部分木は出現箇所ごとに訪問。反復スタックを候補に深さ・スタック安全性を検証する。Fold/専用走査結果型は初期対象外。

## 3. Inspectionの設定契約

- GenerateInspection、InspectionIgnore、InspectionKey、InspectionId、InspectionAtomic、InspectionStructuralを維持。比較設定と表示設定を分離する。InspectionOptions.CreateBuilder、For<T>、Member(selector)、Elements<TElement>の型安全なスコープとInclude/Ignore、Atomic/Structural、Equality(comparer, policyId)、Positionalを維持。
- Key<TKey>(Expression<Func<T,TKey>> member, comparer?, policyId?) は直接メンバー指定を維持。型/Elementsスコープに KeyBy<TKey>(Func<T,TKey> selector, comparer?, policyId?) を追加し、任意の計算済みキー（タプル/record等）を許す。where TKey:notnull。旧2成分専用Keyオーバーロードは廃止。戻り値の非null・一意性を検証し、キー内部のnullはキー型の等価性に従う。安定したセレクター・Comparerを要求。KeyByはメンバー由来書式を暗黙推論しない。InspectionKey属性は単一メンバーを維持。
- 比較設定は軸ごとに member options > type options > member attribute > type attribute > default。Identityはcollection member Elements > element type Options > InspectionKey > positional。正確な宣言型で解決。同一スコープ・軸の競合はエラー。Buildで独立不変snapshot、計画キャッシュ。InspectionのPath別設定は初期対象外（表示設定のPath指定とは別）。
- Formatter/DisplayNameはInspectionOptionsからPresentationOptionsへ移管。PresentationFormatterAttribute、PresentationResourceAttribute、PresentationResourceKeyAttribute、IPresentationFormatter<T>、PresentationFormatTarget（Value/Element/Key）の命名を採用。Display/DisplayFormatの標準対応を維持。書式のスコープは型・メンバー・要素・キーの型を固定し、元Pathだけ汎用型指定を許可する（2026-12-09承認）。
- Inspect/DiffでProjectionや表示書式を実行しない。必要な宣言メタデータ・既定設定を保持し、出力段階で上書きできるようにする。

## 4. 表示・比較表示の確定要件 R01–R12

| ID | 要件 | 受入条件 |
|---|---|---|
| R01 | 比較意味論と表示構造の分離 | 同じドメイン構造を比較。単一表示・差分ツリーの構造は元と異なってよい。変換しても元のIdentity/Path/Change/等価性は不変。異構造を正規化して等価判定する機能は対象外。 |
| R02 | 差分ツリーの情報量 | 変更のみ（必要な祖先含む）と未変更も含む全体表示を切り替え、同じ構造変換を適用。Change列単独から全体復元は要求しない。 |
| R03 | 追加・削除部分ツリー | 部分木全体の内容・空Groupを保持。通常と同じ変換を適用。部分木追加削除と個別Scalarの追加削除を区別し、展開/要約可能。UIの折りたたみは範囲外。Flattenで消えたGroupのChangeも追跡。 |
| R04 | Identity・表示キー・位置の独立 | 比較用内部IDと表示用メンバー/元位置/投影位置の連番を独立設定。左右の実キー・位置・表示キーを参照できる。重複表示キーや変更は照合に影響せず、元の値変更と相対順序変更を区別。表示順で比較順を変更しない。 |
| R05 | 比較対象と表示対象の独立 | 単一/差分表示で別の除外設定を利用可能。非表示差分の存在を検知し、除外解除で詳細確認。ProjectionIgnoreした項目も表示キー等の情報源にできる。非表示と実際の欠損を区別。InspectionIgnoreによる未取得データの扱いは設計検証事項。 |
| R06 | Flatten・名前合成 | ネストした階層省略、名前連結の有無・区切り文字、ローカライズ後の順序通りの合成を提供。同名表示は許容し上書きしない。元Path/Identity/Change、空Groupや省略Group自身の変更を保持。 |
| R07 | 辞書のリスト形式 | Mapキーを独立項目とし値と行を構成。キー付きリストの連番化とは区別。Scalar/Group/空Groupを保持し、人工行・キーによる意味論上の変更を捏造しない。 |
| R08 | Declarative First | ProjectionIgnore/ProjectionFlatten/ProjectionAsListを含む標準構造・除外・静的メンバー表示順を属性から指定できる。動的設定は必要時の上書き中心。属性記述順で結果が変わらない。静的表示順は比較順に影響しない。動的値条件Filter/Sort専用APIは初期必須でなく、外部LINQ/UIとの合成を検証。 |
| R09 | 書式・ローカライズ | メンバー/Enum表示名、数値/日時・単位、複合キー、カスタムFormatter、Culture/UICulture、Flatten後の名前合成。属性優先・動的上書き。元の異なる値が同一表示文字列なら検知可能。自動書式変更なし、元値を参照可能、警告表示はUI。 |
| R10 | 異なる部分ツリー | 同じドメイン構造内のScalar/Group・Nullable・比較ポリシー等の境界。左右の部分木を参照でき、null/欠損を区別。対応不能な子の同一性を捏造せず、全体の構造変更・ポリシー変更を保持。 |
| R11 | 表示設定の再利用 | 属性の個別/一括無効化・上書き、不変の用途別設定を再利用。型・宣言メンバー・元Path単位で指定。表示設定だけ変更しても再Inspection/再Diffしない。 |
| R12 | 性能・評価方式 | 表示未使用時に変換/書式を実行せず、直接Diffの短絡を維持。不要な全体処理・再計算・複製を抑制し、Immutableデータ/設定を並行共有。生成AOT範囲を維持。先行/遅延、構造共有、キャッシュは実測で選択する。 |

### 宣言的Projection（2026-12-09 ユーザー承認）

- ProjectionIgnore / ProjectionFlatten / ProjectionAsList はプロパティ・フィールドに適用する。ProjectionIgnoreは比較対象を除外しない。
- ProjectionFlattenは引数なしを基本とし、名前付きプロパティ ComposeName=false、Separator="."。Objectの子をObject親へ昇格する。
- 静的表示順は標準DisplayAttribute.Orderを利用する。未指定は既定の元順を維持する。比較順・Identityとは独立。
- ProjectionAsListはキー付きシーケンスの表示連番化。AsEntriesは専用属性を追加せず動的設定で指定する。
- Generator・Reflectionは宣言メタデータを保持する。適用はProjection時のみ。公開ProjectionOptionsの詳細は統合レビュー文書に従う。

### nullと構造変換（2026-12-09 ユーザー承認）

- Flatten対象がScalar(null)の場合、出力ノードを生成しない（0件への変換）。空Object Groupは空Groupとして保持する。元のInspectionNode、Path、Changeは変更しない。
- nullとGroup間の変化は元のChange.Modifiedを保持し、昇格した子に独立したAdded/Removedを生成しない。省略側の表示は非表示として可視性を集計し、元スナップショットまたはFlatten解除によってnullと欠損を区別できる。
- AsList / AsEntriesは親ノードを除去しないため、null側はScalar(null)としてそのまま表示する。

## 5. 検証シナリオ

S01 中間階層Flatten、S02 キー付き一覧連番、S03 内部ID非表示、S04 辞書行、S05 外部抽出・整列との合成、S06 標準/詳細切替、S07 ネストFlatten、S08 同名表示、S09 キー付き左右挿入削除・順序変更、S10 非表示差分、S11 型/メンバー設定、S12 元Path例外、S13 差分Flatten、S14 AsList左右照合、S15 追加削除部分木・空Group、S16 非表示と欠損、S17 AsEntries左右照合。加えて書式衝突、カルチャ、構造境界、同一表示キー、異なる実キー表記、再表示時の無再比較、並行共有を検証する。S05は任意Filter/Sortをライブラリに実装する要求ではない。

## 6. 品質・配布要件

- v2診断改善を継承し、診断の対象・原因・修正方法を自己完結的に提示。AnalyzerReleasesの管理、生成コードのコンパイル検証を維持する。
- 全public/protected API（生成用Runtimeを含む）および利用側に生成されるInspect/Diff等のXMLドキュメントを日本語で整備。用途、引数、型、戻り値、重要な制約・例外・遅延・比較契約・既定値を記載。生成専用APIは明示。GenerateDocumentationFileとCS1591警告エラーを有効化し、各TFMのnupkg内XML、代表member ID、生成コメント、独立Consumerを検証する（#91）。
- 利用側AI向けAgent SkillをNuGetの `skills/structuralinspection/SKILL.md` と必要なreferencesに同梱。開発AGENTS.mdと分離し、パッケージの版に対応した契約・利用例・注意点・診断解決を同梱。利用者が明示的に発見/インストールできる方式を検証。buildTransitive等で勝手に利用者ファイルを書き換えない。全エージェント自動発見は保証しない（#92）。
- 日本語README、現行仕様、現行利用ガイド、実行可能例、変更履歴、公開APIスナップショット、両TFM、Linux/Windows、警告エラー、実パッケージConsumer、Native AOTを検証。既存CI品質ゲートを維持。
- 独立参照モデル、有限ドメイン全列挙、回帰テスト・PBT、必要に応じDafny・ミューテーションテストで正当性を検証。性能計測と正当性の判定を分離する。生成コードサイズ、割り当て、保持メモリ、短絡/全件・部分/全/反復表示を代表ケースで評価し、重大な退行をリリース前に解消する。軽微な劣化や内部最適化の残課題は記録して後続へ分離できる。
- 3.0.0安定版はリリース監査と明示承認後。プレリリースは信頼できる環境でpackし、公開CI Artifactにnupkgを置かない、既存安定版・タグ・配布物の上書きなし。v3内で互換性管理を開始し、不要なv2互換APIを設けない。

## 7. 初期範囲外

公開Lazy Inspection/InspectionView (#96)、多次元配列 (#47)、任意の部分木間Diff、異なるドメイン構造の意味論的正規化、汎用Tree LINQ/Rewrite/WithChildren・任意の階層追加・移動・複製・GroupBy、汎用パッチ/シリアライザー/UIレンダラー。専用の動的値Filter/Sortや宣言的な値ソートは初期必須ではない。表示パスの独立公開API、追加便利APIは実用シナリオと実現性を確認して決定する。

## 根拠と履歴

#93（R01–R12・表示・共通比較カーネル）、#94（Path）、#95（公開モデル・比較・設定・Traversal）、#91/#92（配布品質）、#89/#90（診断）、#96（将来検討）。過去Issueの提案が本書の確定要件を上書きすることはない。未確定の公開API・評価方式は設計検証計画に従い確定する。

### 公開APIの削減（2026-12-09承認）

- 3 BuilderはCreateBuilderから構築、結果型ScalarChangeDisplayは外部構築・更新不可。ProjectedNode.Value / ProjectionSource.HasChangesは非公開。ProjectedNode.DirectChange、元Node/Path/Source、直接Diff/Scalar/Pathの既定表示を維持する。
- InspectionArray<T>の具体列挙子は専用structとし、ImmutableArrayの格納実装を公開しない。IReadOnlyList<T>・順序付き等価性・default空を維持する。
- 型付きPresentationスコープから汎用Path設定の継承を除去する。型スコープのFormatterは同一宣言型の値/キーに共通適用。要素・キーの個別設定はElements<T>()/Keys<T>()、元PathはFormatter<T>/KeyFormatter<T>。CIで実パッケージの公開APIスナップショットと両TFM一致を検証する。
