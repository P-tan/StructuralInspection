# v4 公開API統合レビュー

2026-12-11 / #135 #153 #150 #96 #137。設計レビュー。承認済みのCompare契約と未確定の命名・型候補を区別する。既存リリースは変更しない。AGENTS.mdを設計原則の正本とする。

## 根拠と監査範囲

v3.0.0タグの docs/v3-public-api-candidate.txt（535行）とmain（551行）の集合差: 削除0、追加16行。ComparisonRow / ComparisonRowOrder / ProjectionTraversalの3型および対応シグネチャの追加。mainのtype行は70型（nested/生成専用含む）。これらはリポジトリ内の公開API記録であり、今回実パッケージから独立抽出した結果ではない。#149 Flattenローカライズの追加API（mainへマージ済み）、#137 Renderer、#151 Catalog、#159 Lazyの候補は別枠。最終監査で安定版実nupkg・生成コード・v4最終パッケージを照合する。

## 1. 統合方針

- v4の単一メモ化Lazy Inspection（immutableで安定した入力）。Eager専用モデル/APIやEvaluationModeは原則追加しない。全件評価・同値性・ハッシュは同じモデルから必要時に評価。例外・並列・参照解放・循環・性能は#96で検証。
- Inspection（意味論・値取得）、Comparison（差分）、Projection（形状）、Presentation（表示）、Field Catalog（宣言・選択）、Renderer（出力）を分離し、比較エンジンを複製しない。
- 型名は概念の単数形。複数要素を返すプロパティは複数形。異なるID概念をドメイン型で分離。stringは属性・永続化等の境界。
- 既存公開済みv3の契約・タグは変更しない。v4の不要な互換alias/Obsoleteは残さない。v4の安定版以降は同一major互換性CI。
- AOTは費用対効果による対応目標。Generatorは静的診断・型安全・性能のため優先。

## 2. 全公開型の一次レビュー（mainの70型）

以下は型単位の候補。メンバーの最終署名・nullability・生成コードとの整合はPoC後に二次監査。

| 現行型（名前空間StructuralInspection） | v4候補 / 判断 |
| --- | --- |
| Change, Change.Added, Change.Modified, Change.Removed, Change.Reordered | 維持。元イベント4種を保持。部分ツリー値がLazyになってもイベント件数・意味を変えない。Equals/Hash/ToString/Debuggerが起こす評価を監査 |
| CollectionPolicyChange | 維持。複数フラグを表すが型は単一の変更概念 |
| Comparison | 維持。Before/After/ChangesのLazy評価契約を再設計。ChangesはIEnumerable<Change>、HasChangesで最初の差分に短絡する（承認済み）。全Alignmentや全差分を強制しない。部分列挙・反復・並列・保持メモリを検証 |
| ComparisonRow, ComparisonRowOrder | 維持。照合Source+Role、左右深さ、Before/After順序 |
| DisplayKeyKind | 維持。Member指定のstringをMemberIdに変更候補 |
| GenerateInspectionAttribute | 維持。宣言生成の入口。GenerateFieldCatalogとの重複をPoCで評価 |
| Generated.GeneratedMember<T>, Generated.GeneratedSchema<T> | 単数形維持、型引数TSource等を意味に合わせる。Generatorとruntimeの契約は同一パッケージ内部用途。Catalog/Lazy共通記述子を検証 |
| Generated.GeneratedShapes | GeneratedSchemaFactory候補。Factoryが担う生成用構造/メンバー構築を明示。生成コードを同時変更 |
| GroupKind | 維持。5種の比較意味論 |
| IPresentationFormatter<T> | 維持候補。TValue。CultureInfoのみからPresentationContext全体を受け取る候補を比較。UICultureと数値Cultureを区別 |
| InspectionArray<T>, InspectionArray<T>.Enumerator | 維持候補。順序/値等価、default空。Lazy格納の実現性#159。Count/Index/列挙/Equals/Hashの評価契約を明記 |
| InspectionAtomicAttribute, InspectionStructuralAttribute, InspectionIgnoreAttribute, InspectionKeyAttribute | 維持。意味の重複・優先度を再確認 |
| InspectionIdAttribute | 維持候補。MemberId用の文字列属性境界。FieldIdと区別。属性名のInspectionMemberIdへの変更は利便性と概念整合で判断 |
| InspectionElementOptions<T,TElement> | InspectionElementScope<TDeclaring,TElement>（Tはメンバー宣言型。実装の型引数を確認） |
| InspectionMemberOptions<T,TValue> | InspectionMemberScope<TDeclaring,TValue> |
| InspectionTypeOptions<T> | InspectionTypeScope<TSource> |
| InspectionNode, InspectionNode.Group, InspectionNode.Scalar | 名称/直和型を維持候補。メモ化Lazy、構造/値取得、等価性、診断表示を再設計 |
| InspectionOptions, InspectionOptionsBuilder | InspectionConfiguration / InspectionConfigurationBuilder |
| InspectionPath | 維持。相対パス・root・型付きsegment。永続FieldReferenceとは別概念 |
| InspectionRuntime | 生成用FormatFlags/FormatValueの所属をGenerated名前空間内に移す候補。一般利用APIから隔離。Generator専用の公開が必要な範囲だけ |
| InspectionTraversal | 維持。GetChildren/EnumerateNodes/EnumerateScalars/TryGetNodeのLazy契約を検証。instance化で責務が混ざるならextensionを維持 |
| PathSegment, PathSegment.Index, PathSegment.Key, PathSegment.Member, PathSegment.Root | 維持。Member.IdをMemberId型へ、Keyは型付き値/比較ポリシー。Indexは位置であり永続キーでない |
| PresentationCollectionScope<T> | 維持（TValue等へ型引数明確化）。要素/キーの共通設定スコープ |
| PresentationContext | 維持。Culture/UICultureを明確に分離 |
| PresentationFormatTarget | 維持 |
| PresentationFormatterAttribute, PresentationResourceAttribute, PresentationResourceKeyAttribute | 維持。全表示文字列のローカライズとresource keyカスタマイズ |
| PresentationMemberOptions<TValue>, PresentationTypeOptions<T> | PresentationMemberScope<TValue>, PresentationTypeScope<TSource> |
| PresentationOptions, PresentationOptionsBuilder | PresentationConfiguration / PresentationConfigurationBuilder |
| PresentationScopeOptions | PresentationScope（非generic path scope） |
| ProjectedComparison, ProjectedNode | 維持。境界遅延/可視性/左右対応の契約は#96/#137 |
| ProjectionAsListAttribute, ProjectionFlattenAttribute, ProjectionIgnoreAttribute | 維持。#149のseparator resource対応を統合 |
| ProjectionOperations | ProjectionTransform候補。Project extensionの役割を明示。型の単数形とし、利用コードの .Project は維持 |
| ProjectionOptions, ProjectionOptionsBuilder | ProjectionConfiguration / ProjectionConfigurationBuilder |
| ProjectionOrigin, ProjectionRole, ProjectionShape, ProjectionSource, ProjectionVisibility | 維持。元Path/値/対応と投影形状・可視性を区別。遅延Sourceの契約検証 |
| ProjectionPresentation | 維持候補。GetDisplayName/Value/Key/ChangeDisplayとField Catalog共通表示解決。重複するAPIを追加しない |
| ProjectionScopeOptions, ProjectionTypeOptions<T> | ProjectionScope / ProjectionTypeScope<TSource> |
| ProjectionTraversal | 維持 |
| ReflectionInspection | 維持。Generatorと明確に分けた入口 |
| ScalarChangeDisplay | 維持。表示衝突の検出 |
| SnapshotComparison | InspectionComparison候補。Lazy化でSnapshot語がEagerを誤解させない名称に。Compareのextension利用形は維持、公開Diffは廃止（承認済み） |

設定型の命名規則: 不変の集約はConfiguration、構築はConfigurationBuilder、局所の設定コンテキストはScope。TSourceは対象/論理View型、TDeclaringはメンバー宣言型、TValueは値型、TElementは要素型、TKeyはキー型。一般配列Tはそのまま。Optionsを機械的に除去するのではなく責務に応じて改名する。

ドメインIDの候補: MemberId, CatalogId, FieldId, KeyCodecId（必要な範囲のみ）。既存のstring policyIdは比較契約を表す独立型にするか、永続化契約と合わせて検討。任意の表示文字列・resource key・インデックスをすべてwrapper化しない。永続IDはOrdinal、非空、暗黙string変換なし。CLR属性はstring入力を許し生成時検証。

## 3. v4の使用形（設計案、未実装）

```csharp
var configuration = InspectionConfiguration.CreateBuilder()
    .Build();
var inspection = model.Inspect(configuration); // memoized Lazy
var comparison = before.Compare(after, configuration);
bool hasChanges = comparison.HasChanges; // 最初の差分で短絡
var changes = comparison.Changes; // IEnumerable<Change>、遅延・再利用
var projected = comparison.Project(projectionConfiguration);
var text = projected.RenderMarkdown(context, renderConfiguration);
```

Inspect/Compareを単一の基本入口とする。2026-12-11の[#96承認記録](https://github.com/P-tan/StructuralInspection/issues/96#issuecomment-7612269829) に従い、生成・Reflection・取得済みルートの公開Diffを廃止し、HasChangesとChangesへ統合する。開発版4.0.0-alpha.1へ切替える。短絡、順序、共有キャッシュ、例外、並行性、性能を回帰検証し、内部高速経路は必要なものに限る。Lazy単一契約で別InspectEager/InspectViewを追加しない。比較前後の異なるProjection/Presentationは維持。Changesの型はIEnumerable<Change>に変更する。ProjectionVisibilityの完全判定とCollapsed表示の枝刈りを混同しない。

Field Catalogの宣言・ID・選択・準備契約は docs/field-catalog-contract.md（#151）を正本とする。Catalogの準備済み選択を既存Inspect/Compare/取得に接続できる最小APIを評価し、選択専用比較エンジン・同じ表示規則の重複を避ける。

Rendererの既存設計候補（docs/v3.1-rendering-contract.md）は、RenderOptions→RenderConfiguration、PathFormatOptions→PathFormatConfiguration、RenderLabels→RenderLabel（単一ラベルと混同するならRenderLabelSetのような単数集約名）を候補として見直す。RenderLayout/ComparisonValueLayout/SubtreeExpansionの直和型とMarkdown/HTML出力契約は維持候補。ラベル集合・パス書式の具体名はCatalog共通表示契約とまとめて確定。

## 4. 互換性・品質と残りの決定

- 上表の改名は主にソース/バイナリ非互換。既存v3のreleaseは変更しない。Field参照永続化は新機能で、v4安定契約確定後に互換性ゲート。既存の比較用ID値・Pathの意味をむやみに変更しない。
- #149で追加候補のFlattenWithName、SeparatorResourceKey/Type、GeneratedShapes.MemberWithSeparatorは名称変更後のスコープ/Factoryへ反映。固定文字列とculture resolverの契約を保持。生成専用APIを必要以上に増やさない。
- 実装着手前に、メモ化Lazyの計測（全評価/反復/部分/並列/参照保持）、カタログ生成・汎用合成、永続化準備、左右の投影可視性の契約を確認する。
- 重要な公開契約のレビュー: (a) Group.Childrenの型/評価契約、Change/Comparisonの値等価性・例外、(b) FieldCatalogの選択と比較の接続、(c) Formatterのcontext対応、(d) 永続参照/manifestの最小公開面。型名変更だけでなく利用コード例と破壊範囲を明示してレビュー。
- 最終的にv3.0.0実nupkgのAPI抽出とv4候補の差分、生成される全Inspect/Compare/Field Catalog署名（Diff統合の判定を含む）、全public/protectedメンバー/新規型の二次監査。ドキュメント・Skill・実行例・ApiCompat・品質ゲートを更新する。

## 5. API簡素化の二次候補（2026-12-11）

目的は名称だけでなく、利用コードで必要な概念・評価方式・型変換を減らすこと。以下は検証・レビュー候補であり確定APIではない。

| 現行API上の観察 | v4候補 | 評価条件 |
| --- | --- | --- |
| CompareとDiffの分離 | Compare.HasChanges / Compare.Changesに一本化（承認済み、#96） | 短絡性能、再列挙、元ノードと差分の共有、途中放棄時リソース、保持メモリ |
| InspectionArrayはCount/Index/値等価を公開 | 子の列挙/ランダムアクセスの必要性に合わせ維持、ChangesはIEnumerable（承認済み） | Countが全評価を起こす対象を明示。配列にすべきでない遅延結果に配列型を強制しない |
| IPresentationFormatter<T>.Format(T,CultureInfo)・各Formatter delegateはCultureInfoのみ、PresentationContextはCulture/UICultureを独立保持 | Formatterは一貫して(TValue,PresentationContext)を受ける候補、数値書式にCulture、翻訳にUICulture | 属性/Generator/Reflection/Scalar/Key/Field単位/Rendererの全経路で同一結果。既存CultureInfo overloadをv4で重複保持しない。Label/区切り等はUICultureが十分ならそのまま |
| ProjectionScope.DisplayKey(kind,string? memberId) | 専用のMemberIdを使う。静的に対象型が分かるScopeで型付きselectorも検討 | KindとMemberIdの不正組合せを表現しにくくする。不要な追加型・overloadを避ける |
| GetDisplayName/Value/Key/ChangeDisplayは投影・元ノードで入口が異なる | 共通表示解決を内部で再利用、Catalog/Renderer/GUIで同じ名称/パス/書式。元Scalarへの設定適用も評価 | 形状変更と元値の区別、左右別設定、表示衝突、同一処理の再評価回避。UI専用型や第二の表示エンジンを作らない |
| InspectionPathは公開Create/Appendを持つがsegment生成は内部 | 動的FieldReferenceを永続選択の主入口とし、InspectionPathは元構造の参照に限定。直接path構築の必要性は具体用途で再評価 | キーComparerのないPathSegment.Keyを不用意に公開生成しない。MemberIdとFieldIdの混同防止 |
| 設定BuilderはInspection/Projection/Presentationで別、For/Member/At等の選択軸に差 | 共通命名/意味を揃える。ただし責務に無いAtや汎用Builderは追加しない | 構成の独立再利用、型検証、Generator/Reflection、Builderの不正組合せを事前拒否 |

### Compare PoCの注意
#160は現行直接Diffのiteratorを一つ保持し、prefixを再利用する試験。Anyの最初の差分で止め、再開/並列/例外を検証する。これは内部実装候補の一つであり、独立のBefore/After取得と同じ値キャッシュを共有する実証ではない。iteratorを最後まで消費しないとDisposeが遅れる問題があるため、製品案ではメモ化ノード上の再開可能な比較状態/共有キャッシュ等も検討する。利用者にIDisposableの管理を要求する前に、リソースを持たない比較カーソルの実現性を評価する。


## 6. Lazy統合の契約候補と検証到達点（2026-12-11）

- #159〜#172はCI成功。#169の等長flat positional sequence、8192行で同一runnerの現行Diff.Any変更なし703µsに対し327µs、全変更の列挙1.52msに対し1.86ms、先頭変更0.51µsに対し1.86µs。値cacheと公開nodeの生成を分離する方式を有力候補とする。汎用形状の性能保証ではない。
- #170の単一宣言キーflat rowでキー/値キャッシュ共有、#171で実効生成スキーマと5形状の汎用Lazy取得、#172で投影子展開・厳密可視性の遅延が限定fixtureで成立。#173では投影/可視性共有と非表示境界の枝刈りを試験中。これらのspikeをそのまま製品にマージするのではなく、共通内部契約に収束させる。
- 公開API候補: Inspect/Compareが返す同一結果を部分評価/全評価/再列挙。未訪問部分のgetter・比較・投影は必要時のみ。成功した値の再取得はしない。例外・並行性の最終保証は統合試験で決める。メモ化とは公開Nodeの参照同一性を必ず保証することではない。
- Group.Childrenは既存InspectionArrayを維持候補（Countは直下の構造確定を要求し得るが子値の全取得は要求しない）。Comparison.ChangesはIEnumerable<Change>、HasChangesは最初の差分まで短絡する（承認済み）。Countの専用公開APIは設けない。Equals/Hashは比較対象の全値を評価し得ることを明記する。
- ProjectedNode.Childrenの既存IEnumerableは維持候補。ProjectedComparison.Changesは厳密Visibilityを保持し、未評価/折りたたみをHiddenと扱わない。厳密集計を要求した場合は必要な枝を評価する。表示行とcoverageは共通処理で計算する。RendererのCollapsedは表示走査の選択であり比較・投影意味論を変えない。デバッガの暗黙全評価は禁止。
- 製品実装: #177〜#180をmainへ統合し、公開Diff削除・Changes型変更・HasChanges・Lazy Inspection・型付き位置/キー/Scalar経路を実装。旧直接比較カーネルを撤去済み。保持メモリと代表性能は#179のCIで測定。Catalog準備済み選択は#181で内部接続に着手。Formatterのcontext変更やその他の命名・型は最終APIレビューで確定する。安定版の公開は別承認。


## 7. mainの公開面と次の統合レビュー（2026-12-11、#193）

基準: main 96f7102a（#197統合後）。docs/v3-public-api-candidate.txt は559行、type行70（nested/生成専用含む）。これはCIで照合する公開API記録であり、リリース済み実nupkgの独立抽出ではない。#178/#179で実装したCompare一本化・ChangesのIEnumerable化・HasChangesは現在の公開契約に反映済み。この基準時点ではInspectionOptions/ProjectionOptions/PresentationOptionsの名称を維持していた。後続の改名は§8を参照。型付きID、PresentationContextを受けるFormatterは未確定。Catalog/Rendererは公開型としてまだ含まれない。

| 領域 | mainで実装済み | 追加公開面のレビュー候補 |
| --- | --- | --- |
| Inspection/Comparison | Inspect、Compare、HasChanges、Changes、Before/After、InspectionArray、Lazy | 設定型・生成専用型名、評価契約の最終監査 |
| Projection | Project、左右別Projection、行照合・可視性、遅延展開 | Field Catalogの論理Path・元Path・Map entryの統合 |
| Presentation | 既存型/メンバー/元Path、GetDisplayValue/Name/ChangeDisplay、Culture/UICulture | Field IDによる型検証済みFormatter、Contextの一貫適用 |
| Field Catalog | 内部CatalogPlan、準備済み選択、Lazy session、論理比較、永続キー、Manifest、静的数値分類・許容バリアント意味ID | FieldCatalog<TSource>、FieldDefinition、CatalogId/FieldId/FieldReference、選択・束縛、検証済み選択計画、値取得・互換性診断 |
| Renderer | 比較/投影の行と既存Presentation | Markdown先行、HTML後続、RenderConfiguration、レイアウトと左右値配置 |

R10 (#193) 検証結果: #195（48776489587）でアプリ所有atomic直和と型付きComparer、6状態・表示衝突・元ノード共有が両経路で成立。#196（48776826628）と#197（48777542541）は全必須CI成功・main統合済み。#198（48779127384）は全必須CI成功、独自ドメイン型adapter経由で静的格納型/基本型、Manifestの意味契約、基本値だけへの型付きFormatter、既存比較/Projectionの再利用を検証。#195/#198はマージ禁止。#198は型単位登録・Mapキー除外・契約優先の実験であって、公開拡張APIではない。Culture/UICulture分離、Field ID単位、基本値nullと格納nullの独立契約、反復scopeの欠損、性能は残る。

次の公開APIレビューでは宣言・静的選択・取得/比較・表示を一連の利用例として評価する。以下は設計案であり、実装済みシグネチャではない。

```csharp
// 現行公開API（型名変更前）
var inspection = model.Inspect();
var comparison = before.Compare(after);
bool changed = comparison.HasChanges;
IEnumerable<Change> changes = comparison.Changes;
var projected = comparison.Project();

// 以下は候補を示す擬似コード
// catalog: FieldCatalog<Method>, selection: 検証対象の固定Field参照/束縛
// prepared: 検証済み選択計画（同一catalogで複数入力に再利用）
// selectedComparison: 同じComparison型による論理比較
// presentation: Field ID指定の型付きFormatterを解決した設定
// selectedComparison.Project().RenderMarkdown(context, renderConfiguration);
```

公開面を確定する前に判断が必要な点:
- 独立 View は MapSource、ルートへの追加は Extend を使う。元の Path を維持し、追加した View にだけ識別用の親を付ける。
- FieldDefinition.Repetition は繰り返しに限り FieldRepetition を返す。既存の GroupKind と宣言型 ElementType / KeyType で選択 UI が ByIndex / ByKey を判別できる。実データのキー一覧や内部索引は公開しない。
- RepeatBinding の Where<TValue> は宣言型の値、WhereDisplayValue は指定したカルチャと表示設定で解決した文字列に条件を適用する。前後のどちらかでも一致すれば比較し、辞書のキーと値の両方を選んでも同じ追加や削除は 1 件とする。
- 実行時の選択は FieldSelection と RepeatBinding、検証済みの PreparedFieldSelection<TSource> に決定。FieldValue.Present / Missing / NullAncestor を区別し、Compare の戻り値には既存の Comparison を使う。
- Field Catalog 生成入口は独立した GenerateFieldCatalog と partial 型の CreateFieldCatalog() に決定。生成専用 GeneratedSchema の取得メソッドと GeneratedMember.Create の fieldId 引数を追加。共有スキーマにより両属性指定時の重複を避ける。定義取得の範囲は [契約](field-catalog-contract.md) を参照。
- Field参照の定義IDと具体インスタンス束縛、元Pathと論理Pathの区別、選択計画とsessionの公開要否。固定選択の実行に必要な操作だけを公開。
- 通常Tをそのまま扱い、代替値が必要な項目だけFieldValue<T>候補またはアプリ独自型を使う。基本型、格納型、数値カテゴリ、null/許容variant契約の明示。型付き基本値Comparer/Formatterを既存契約へ合成。
- FormatterはPresentationContext全体を受ける方式を優先評価する。数値Cultureとコード翻訳UICultureの分離、Field ID単位の型検証と優先順位、元Scalar/投影/Rendererの同一結果を検証。
- RendererのMarkdown/HTML、設定名、ラベル集合、public/protected inventoryの実パッケージ照合。丸め設定・保存・UI・テンプレートはアプリ責務のまま。

公開型名・署名・意味論は最終レビューで承認する。内部PoCの成功を公開契約の承認とみなさない。v4安定版・タグ・パッケージ配布は別承認。


## 8. 改名の先行実装とField優先（2026-12-11、ユーザー合意）

§2の具体名のうち次の17型の改名を先行する。既存v3リリースは変更しない。v4開発版では互換aliasを残さず、Generator/runtime・public API inventory・パッケージHarness・利用例・Skillを同時更新する。旧版そのものを測定するベンチマークと歴史資料は旧名を保持する。

- InspectionConfiguration / InspectionConfigurationBuilder / InspectionTypeScope / InspectionMemberScope / InspectionElementScope
- ProjectionConfiguration / ProjectionConfigurationBuilder / ProjectionTypeScope / ProjectionScope
- PresentationConfiguration / PresentationConfigurationBuilder / PresentationTypeScope / PresentationMemberScope / PresentationScope
- GeneratedSchemaFactory / ProjectionTransform / InspectionComparison

改名のみを対象とし、メソッド・ジェネリック型パラメータ・比較意味論・型付きID導入・FormatterのContext変更は別レビューとする。型名の置換で生成コードに必要な契約を同時更新し、CIの実アセンブリAPI照合を省略しない。

Field Catalogの完成を優先する。メモ化は同一評価結果をGUI・比較・レポート等の複数データシンクで共有する利点があるため、既存のメモ化Lazy契約を維持する。アプリの長期キャッシュは別責務。命名更新後、Field Catalogの統合公開契約・実装に戻る。
