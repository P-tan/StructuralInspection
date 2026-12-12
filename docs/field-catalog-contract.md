# Field Catalog・永続選択・論理表示の設計記録

v4 の現行 API は [公開範囲と制約](v4-surface.md)、[利用ガイド](usage.md#5-field-catalog-と論理比較)、[実行例](../examples/PeakReport/Program.cs) を参照してください。[論理構造と公開 API の責務](logical-structure.md) に選択と投影の境界を示します。

以下は設計時の要件・候補・検証経緯を含みます。検討時のコード例には未採用の API もあります。生成済みグループ直下への任意の項目追加（[#273](https://github.com/P-tan/StructuralInspection/issues/273)）と全項目の永続契約検査（[#274](https://github.com/P-tan/StructuralInspection/issues/274)）は v4.0 の公開範囲外です。

## 1. 合意済み要件とスコープ

- R01: 構造レポート・差分表示・項目選択UIで論理項目名・書式・多言語化を共用する。ツリーとフラットリストで同じ項目IDを使う。ツリー/テーブル出力と任意配置の個別値取得に対応。
- R02: ドメイン型への宣言から自動生成を第一選択とする。論理構造が乖離する場合は独立論理Viewを宣言し、実行時に型付きGetterで値を取得する。計算フィールド、null/空コレクションでも宣言型からの一覧取得を可能にする。静的定義に値取得を要求しない。
- R03: 外部から宣言型カタログを合成しフィールドを追加できる。元定義を上書きしない。独立名前空間と既存グループへの配置を扱う。
- R04: 永続的なフィールド識別・選択・順序、動的コレクション/キー付き構造、保存済み設定の長期再利用。後方互換必須、前方互換は未知ID・未知種別・未対応版を検出できること。未知データを黙って失わない。
- R05: 宣言単体の不正をビルド時、公開済み契約との差異をビルドまたはテスト時に検出する。過去設定で検証する。
- R06: グローバルに一意のプレースホルダーに任意項目をバインド可能。単一値と繰り返し/部分木出力を区別。
- R07: 必要値のみ遅延取得・書式化する。元の完全比較/検証の意味論を黙って緩和しない。#96と合同PoC。
- R08: フィールド単位の型付きFormatterと宣言的既定Formatter、既存多言語機構の再利用。アプリがグループ/個別の設定を実効Formatterに解決できること。丸めや翻訳で表示衝突しても型付き元値・比較結果を維持する。
- R09: 既存Inspect/Diff/Compare/Projection/Presentationの機能・比較意味論を原則維持。v4ではレビュー済みの非互換API変更を許容。Native AOTは費用対効果に基づく任意の対応目標とし、必須の設計制約にしない。既存生成経路のAOT検証は低コストな限り維持し、新機能に高い追加コストが生じる場合は対象機能と根拠を明示して対応保証から除外できる。既存v3の保証やCIを黙って緩和しない。Source Generatorは型安全性・静的診断・効率性のため引き続き第一選択。Reflectionは明示経路。Simple/Easy、最小公開API、OCP。

- R10（ユーザー合意、#193）: フィールドの基本型と実行時の値バリアントを分離し、数値フィールドが代替文字列・N/A・エラー等を取り得ること。静的基本型で数値書式設定の対象を判定し、型付き数値Formatterは基本値にのみ適用する。元値・状態・欠損の比較意味論と永続互換性を維持する。

対象外: 専用数値丸め・有効数字・書式設定モデル・書式の永続化/継承エンジン、任意delegateのシリアライズ、アプリ固有帳票フォーマット全体の永続化、テンプレート構文/Word等への配置・任意コード実行、pluginロード/DI、汎用ドメインマイグレーション、UIコントロール。数値丸め、書式既定値、グループ設定、永続化/移行は利用アプリ責務（最後のユーザー決定）。ライブラリは安定参照・選択と検証契約を提供する。設定保存全体を保証しない。

## 2. 3種類の構造と比較の境界

ドメイン構造（実データと比較）、論理項目構造（カタログの定義と型付き値取得）、表示構造（Projection/Presentation/Renderer）を分離。カタログは静的で値を持たない。ドメイン型と独立View型と拡張View型は同一内部定義/アクセサー表現へ収束する。

重要: ドメイン比較と論理比較は別の意味論。直接方式でも、拡張や選択によって元モデルの CompareStructure が返す Change は変わらない。独立Viewの計算フィールドは論理Viewの型付き値を左右で比較することを推奨し、元Changeの自動対応・依存関係推論・元イベントとの件数合算は保証しない。選択により比較対象を限定する操作は全件比較の表示フィルターとは異なると明示する。元Changeの関連表示が必要なら明示的な由来を将来検討。計算結果が同じなら論理値の変更なし。全件比較後の非表示と未評価/未比較を区別する。

### Field 単位の値比較

論理比較では、Field に指定した型付き Comparer をドメインの比較設定に優先する。未指定の Field は元の比較設定を継承する。同じ Field への重複指定は同じ Comparer でも設定時に拒否する。ドメイン比較とキー照合には元の設定を使う。両方の比較で同じセッションの取得値、Getter の例外、キー索引を共有する。

Field の明示比較 ID は値の互換性契約に含める。アプリが宣言した比較 ID と矛盾する場合は Manifest の構築に失敗する。未宣言の ID は未指定として扱い、実行時の型名やハッシュ値から補完しない。

## 3. 宣言・完全修飾ID（APIレビュー1）

v4 の定義取得には GenerateFieldCatalog、FieldId と既存属性を使う。
```csharp
[GenerateFieldCatalog("analysis-method")]
public sealed partial record Method(PumpSetting Pump, IReadOnlyList<Peak> Peaks);

public sealed record PumpSetting(double FlowRate);

[GenerateFieldCatalog("analysis-method")]
public sealed partial class MethodView(Method source)
{
    public FluidicsView Fluidics => new(source);
    public IReadOnlyList<Peak> Peaks => source.Peaks;
}
public sealed class FluidicsView(Method source)
{
    [FieldId("auto:m:Pump/m:FlowRate")]
    public double FlowRate => source.Pump.FlowRate;
    public double TotalVolume => source.Pump.FlowRate * 60;
}
```
TotalVolumeの式は例示（固定60分の仮定）。直接方式と独立方式は同一論理カタログの代替定義であり、同時合成しない。既存InspectionId/Key/Ignore/Atomic/Structural、PresentationResource/Key/Formatter、Projection属性を再利用。Catalog生成を既存GenerateInspectionの暗黙の有効化にしない。既存InspectionIgnoreを直接方式で無断復元しない。ProjectionIgnoreは既定表示除外でありセキュリティ境界ではない。選択可否との契約をPoCで確定。

### コードから指定する項目と保存する参照

`GenerateFieldCatalogAttribute.TypedFields` の既定値は false。true の場合だけモデルに `Fields` を生成する。同じ型のグループを複数の場所で使っても、宣言された親からの経路ごとに項目を区別する。明示 ID はカタログ内で一意にする。

- 繰り返しを通らない単一値は `ScalarField<TValue>`。親グループをたどり、`FieldSelection` へ暗黙変換できる。
- オブジェクト要素のリストでは、対象を指定する前の葉 `peaks.Area` は `FieldColumn<TScope, TValue>`。一覧ごとの型で条件の所属を区別し、書式や比較規則も指定できる。要素を選ぶまで `FieldSelection` には変換しない。
- 一覧ごとに `All()`、`ByIndex`、`ByKey`、`Where`、`WhereDisplayValue` のうち照合方法に合う指定を行う。通常のグループはそのままたどる。`runs.All().Peaks.ByKey(7).Area` は、各測定から ID 7 の面積を選ぶ一つの `FieldSelection`。
- 要素指定だけを実行時に決める場合は `FieldSelection.From(peaks.Area, [selector])` で値の宣言型を保つ。項目自体も実行時に決まる場合は `new FieldSelection(reference, selector)` を使う。[追加項目の例](../examples/PeakReport/Program.cs) を参照。

`Prepare` は実効カタログで項目と要素指定を検証する。型付きの選択では値の CLR 型も確認する。

保存するのは従来の完全修飾参照と繰り返し指定。版 1 に CLR 型や生成したスコープ型を含めない。`Restore` は保存時の CLR 型との一致を検証できない。意味や型の変更には [利用側の互換性検査](catalog-compatibility-review.md) を併用する。

### ID

v4 で公開する識別子は CatalogId、カタログ内の FieldId、完全修飾参照 FieldReference の3型。移行・合成時にもローカル ID と名前空間を区別する。いずれも不変の sealed record で、文字列からの暗黙変換は設けない。自動 ID の文法と[版付きの選択データ](#保存用データと検証)を採用した。保存媒体と移行の対応表はアプリが管理する。

- 完全修飾IDは (CatalogId, FieldId)。Ordinal、非空、明示名前空間。表示文字列・型名・現在値・位置・GetHashCode・ToStringをIDにしない。合成後も所属名前空間を維持。
- 明示FieldIdはカタログ内絶対ID。Groupと繰り返しも同じ規則。再利用型を複数配置して明示IDが衝突する場合はエラー。相対InspectionIdを推奨。
- 自動ID文法: `auto:` + slash区切りのタグ付きセグメント（`m:`+member ID、`e`=要素定義、`k`=mapキー定義）。member IDはUTF-8 percent encoding、非予約文字集合[A-Za-z0-9._~-]のみ非エスケープ、16進大文字、正規化なし。例 `auto:m:Peaks/e/m:Area`。オブジェクトの仮想ルートは一覧から除く。単一値・繰り返しのルートは `auto:`。空白だけのIDと不正なUTF-16は生成診断の対象。自動と明示の衝突を拒否するが、旧自動IDの明示固定は許容（同一ID文字列として扱いauto接頭辞を予約禁止にしない）。
- 自動IDは利用箇所の安定Member ID列から導出。親移動で自動IDが変わる場合、以前のIDを明示保持。グループ移動をすべて自動互換とはしない。繰り返しスコープ変更は別契約。明示IDの再利用禁止、廃止/alias/移行はレビュー。
- 永続参照を実行時InspectionPathと混同しない。キー比較ポリシーを含む実行時PathSegmentは直接シリアライズしない。

### 定義取得と View の公開面

次は定義の取得と View の合成に関係する署名の抜粋。選択については第6節を参照。
TSourceはカタログが値取得・論理比較に受け取る入力ルート型（ドメイン型またはView型）であり、個別Fieldの値型ではない。Extend の TView は拡張入力型。ルートは Func<TSource,TView>、繰り返しの各要素は Func<TElement,TView> で変換し、合成結果は FieldCatalog<TSource> のまま。カタログ取得は元データ不要。型名は概念の単数形を基本とする（MethodView/FluidicsView/FieldDefinition等）。複数インスタンスを表すコレクションプロパティ/変数は複数形（Fields/Peaks等）。単一の集約概念はFieldCatalogのように単数形とする。v4では既存型の合理的な非互換改名をレビューの上許容する（#153）。
```csharp
public sealed record CatalogId
{
    public CatalogId(string value);
    public string Value { get; }
}
public sealed record FieldId
{
    public FieldId(string value);
    public string Value { get; }
}
public sealed record FieldReference
{
    public FieldReference(CatalogId catalogId, FieldId fieldId);
    public CatalogId CatalogId { get; }
    public FieldId FieldId { get; }
}
public enum FieldKind { Scalar, Group, Repeated }

public sealed class FieldCatalog<TSource>
{
    public CatalogId Id { get; }
    public bool IsRecursive { get; }
    public FieldDefinition? GetParent(FieldReference item);
    public IEnumerable<FieldDefinition> GetAncestors(FieldReference item);
    public IEnumerable<FieldDefinition> GetChildren(FieldReference? parent = null);
    public IEnumerable<FieldDefinition> GetDescendants(FieldReference? parent = null, int? maxDepth = null);
    public bool TryGetField(FieldReference reference, out FieldDefinition? field);
    public FieldCatalog<TInput> MapSource<TInput>(Func<TInput, TSource> map);
    public FieldCatalog<TSource> Extend<TView>(
        FieldCatalog<TView> extension, Func<TSource, TView> map);
    public FieldCatalog<TSource> Extend<TElement, TView>(
        FieldReference scope, FieldCatalog<TView> extension, Func<TElement, TView> map);
}
public sealed class FieldDefinition
{
    public FieldReference Reference { get; }
    public FieldReference? Parent { get; }
    public FieldKind Kind { get; }
    public Type? ValueType { get; }
    public FieldRepetition? Repetition { get; }
    public string GetDisplayName(PresentationContext context);
}
```
概念シグネチャ（ctor本体省略）。CatalogId/FieldIdは独立した不変ドメイン値型（sealed record classとし、値等価性・Ordinal・null/空白拒否・get-onlyでwithによる不正状態導入を防止）。FieldReferenceも両IDの非null検証・値等価性を保証。stringとの暗黙変換は設けない。属性引数にはC#の制約上stringを使い、生成/Reflection時に検証して型付きIDへ変換する。永続表現は型のCLR名ではなく既存の文字列値と参照構造。TryGetFieldにはNotNullWhenを付与。前回のstring Id/ParentIdでは拡張先を一意に指せないため修正。FieldKindは後続variant追加の扱いを文書化。ValueTypeはScalarの宣言型。Repeatedの型情報はRepetitionから取得する。ルートの仮想Groupは一覧に含めない。GetDescendants は不変定義を親先行の深さ優先順で遅延列挙する。親参照でツリーと一覧を組み立てられる。可変builder、Getter、内部索引、重複UI DTOは公開しない。フルパス表示は既存Presentation/PathFormatの再利用を優先し、カタログ固有の別書式を作らない。具体GetDisplayPathはRendererと共通化できる形を後で確定。
取得には `[GenerateFieldCatalog("method")]` を付けた partial 型の `Method.CreateFieldCatalog(options)`、または `ReflectionInspection.CreateFieldCatalog<Method>(new CatalogId("method"), options)` を使う。options はいずれも省略可能。型引数のないアクセス可能な型を対象にし、外側の型も partial が必要。GenerateInspection は独立して指定でき、単独なら partial は不要。両属性を指定しても同じ生成スキーマを使う。定義の全件数は構築条件にしない。

- `IsRecursive` は実効定義に再帰があり、際限なく深い経路が存在するかを示す。同じ型が左右に現れるだけなら再帰に当たらない。入力や Getter を評価しない。
- `GetParent(item)` は親の定義、最上位なら null。`GetAncestors(item)` は直近の親から最上位までを返し、自身を含まない。最上位の祖先は空。
- `GetChildren(parent)` は直下、`GetDescendants(parent, maxDepth)` は直下から指定深さまでを親先行の深さ優先順で返す。いずれも親自身を含まない。親の省略または null は仮想ルートを表す。単一値の直下と子孫は空。
- `maxDepth` は開始位置の直下を 1 とし、指定した深さを含む。0 は空。負数は `ArgumentOutOfRangeException`。省略または null は子孫すべてを意味し、開始位置から再帰に到達できるときだけ呼び出し時に `InvalidOperationException`。カタログ全体の `IsRecursive` が true でも、有限の枝では省略できる。
- 4 操作とも未知の参照は呼び出し時に `ArgumentException`。不明な参照を許容する場合は先に `TryGetField` を使う。
- 再帰型でも有限の経路ごとに自動 ID を解決する。同じ明示 ID が再帰によって複数の経路を指す場合は構築を拒否する。経路の探索には入力の 256 構造階層の上限を適用しない。実行できない深さの選択は Prepare と Restore で拒否する。実入力では引き続き循環と深さを検査する。

兄弟メンバーは比較用 ID の序数順。繰り返しは要素の定義を一度だけ含み、Map はキー、要素の順。明示 ID は指定した定義のみに作用し、親子関係を ID の文字列から復元しない。宣言型、実効設定、衝突の有無は入力を読む前に確定する。[使用例](usage.md#カタログ識別子)を参照。


## 4. 独立 View と追加合成

`MapSource` で別の入力型から View に変換する。定義や参照は維持し、変換は入力セッションの評価時に一度実行する。`Extend(extension, map)` はオブジェクトのルートに別カタログを追加する。元のフィールドの Path を保つ。追加側の Path の先頭には識別用の親を付け、入力側と追加側の完全修飾参照はそのまま使う。識別用の親は物理的な配置であり、論理項目の定義には含めない。内部 ID の符号化は保存形式ではない。同じ名前空間を二度含む合成は拒否する。[使用例](usage.md#計算項目の-view)を参照。

### グループ・要素ごとの配置（レビュー案）

Extendは不変・追加専用、型付きmapperを値取得時のみ呼ぶ。既存定義と比較契約を変更しない。拡張の宣言型カタログは独立 namespace。既存Groupへの配置は [FieldParent("analysis-method", "auto:m:Pump")] 候補（完全修飾参照）。未解決の外部親は単独拡張定義では依存として保持し、最終合成で検証。循環、重複、非Group親、繰り返しスコープ不一致、依存欠損は診断。合成順に依存するID生成は禁止。依存順合成を初期候補とし、未知親への暫定不正カタログを通常利用させない。根からのmapperだけで任意要素への束縛を推定しない。
繰り返しの各要素への追加は `Extend(scope, extension, map)` で行う。対象の一覧を scope で明示し、元の位置またはキーで照合する。プラグイン除去による未解決IDは明示。プラグイン自身と合成結果のmanifestを検証。

### 合成PoCと構成境界
#165: 型付きgeneric root catalogと単一repeat element catalogの不変合成、外部親参照、重複・循環・非Group親、選択検証、入力ごとの評価sessionにおけるmapper共有を試験。定義・準備段階でmapperを実行しない。既存repeatのキー取得とComparerを所有者に集約し、拡張で再照合しない。CI成功（48688512354）。ネスト/All、正式欠損型、自動生成、既存比較統合、並列/メモ化、性能は未検証。
既存InspectionConfigurationにはIgnore/Include、Atomic/Structural、KeyBy等の形状・意味論を変える設定がある。静的カタログと任意の実行時構成を混ぜるとField ID/Kind/scope/key契約が実際の実行と不一致になり得る。初期設計候補はカタログが宣言・合成時に確定した論理スキーマを保持し、準備済み選択はそのカタログに拘束すること。Presentation/Projection設定は表示層として適用可能。形状・キー契約を変える構成を任意に後付けして同一カタログIDの意味を変えない。必要なら明示的な構成済みカタログ生成とmanifest検証を検討し、実行時構成の具体受入範囲はPoCとAPIレビューで決定する。

## 5. 繰り返しと選択（APIレビュー2）

静的定義と実行時インスタンスを分離。FieldReferenceは定義を表し、実在キーを含めない。個々の値の選択はFieldReference + 外側から内側へ順序付けたscope束縛列。scope IDはRepeated定義の完全修飾ID。
- All: 現在/将来の全要素。子フィールドは固定選択。全要素選択と全子フィールド選択を区別する。
- ByIndex: 位置照合Sequenceの0始まり位置（個体IDでない）。KeyedSequenceの表示行番号を永続個体IDにしない。
- ByKey: Map/Set/KeyedSequenceの元キー。型付き値＋安定codec ID/版＋比較ポリシー契約により現行キーへ解決。任意Comparerの等価類を自動canonicalizeできない。標準対応キーの範囲と独自codec/正規化を別レビュー。キー不在は既知項目のデータ欠損、未知IDとは別。null set要素、特殊文字、型区別、ネスト、Comparer変更を検証。
- 実行時の指定は ElementSelector.All(scope) / ByIndex(scope, index) / ByKey(scope, key)。FieldSelectionはFieldReferenceと外側から内側へ並べた不変ElementSelector列。Scopeを各要素指定に明示して旧設定を別スコープへ誤適用しない。必須scopeの不足/過剰/順序不一致、負のindex、種別不一致は値取得前に拒否。Allは空集合も正常、特定キー/位置不在は欠損。選択集合では同一実行時項目を重複出力しない（重複配置は別のプレースホルダー参照）。Allと具体指定の重複は準備時に拒否し、カスタムComparerによる実行時重複も検出する。永続表現はレビュー候補。
- FieldDefinition.Repetition は Repeated のときだけ FieldRepetition を返し、他は null。Kind は実効設定を反映した GroupKind、ElementType は要素の宣言型（辞書は値型）、KeyType はキーの宣言型（位置列は null、集合は要素型）。入力データや mapper は評価しない。既存GroupKind.Objectは通常Group、Sequence/KeyedSequence/Map/SetはRepeated。ルートコレクションにも明示scopeが必要。Flags等の合成形状はPoC。要素定義のIDは実キーを含まない。
- KeyTokenは永続化可能な不変値（安定KeyCodecId、codec版、文字列payload）の候補。型付きキーをカタログのscopeに対応するcodecでencode/decodeする。codecは可逆かつ現行Comparerで等価なキーに復元することが必要。文字列payloadの一致をキーの意味的等価性としない。標準codecはstring、整数、Guid、enum等の必要な型からPoCし、型の取り違えや範囲外/不正payloadは拒否。独自キー型は利用アプリ提供の型付きcodec（IKeyCodec<TKey>等の候補）をscopeに明示登録。任意objectの自動JSON化、CLR型名による復元、ToStringを永続キーにしない。比較ポリシーの安定ID/版はmanifestで検証、異なる契約への読み替えは明示移行。永続化可能なキーcodec未登録の場合もAll選択は利用可能にする。
- 要素拡張は 3 引数の Extend。元の繰り返しの FieldReference と追加側のカタログ、要素型から View 型への変換を受け取る。元の行と照合規則を維持し、選択された計算項目が必要になるまで変換しない。[一連の利用例](../examples/PeakReport/Program.cs)。
- 宣言カタログは要素の定義を示すだけ。実キー/位置の候補列挙は別の値依存操作。値がnull/空でも定義を失わない。Mapのキー値と値フィールド、Set/SequenceのScalar要素、ネストscopeの所有者を設計。実データなしのUI、実在キー選択のUIは同じIDを利用。
- 比較は同一論理スキーマとキー契約で左右の和集合を照合。既存After優先等の順序。片側欠損とnull/空を区別。Allは単一値プレースホルダーへ暗黙変換しない。選択済みの葉の比較と全件比較のフィルタを区別。

例（未確定の保存参照表現、アプリ文書全体のJSON形式を規定しない）:
```json
{
  "formatVersion": 1,
  "fields": [
    {"field":{"catalogId":"analysis-method","fieldId":"auto:m:Pump/m:FlowRate"},"bindings":[]},
    {"field":{"catalogId":"analysis-method","fieldId":"auto:m:Peaks/e/m:Area"},"bindings":[
      {"scope":{"catalogId":"analysis-method","fieldId":"auto:m:Peaks"},"kind":"all"}
    ]}
  ]
}
```
既定は固定葉リスト、順序保存。Group選択のうち将来の子も含める動的選択は明示的な別種別にするか延期。UIの三状態チェックはアプリ責務。Treeは必要祖先を保持し兄弟順、Flatは選択順を表現可能。階層と矛盾する任意順の意味を混同しない。Flatten/AsList/AsEntries/Ignore/changesOnlyとの優先順位、選択外のChangeのVisibility・集計、合成行の参照を#137との統合時に確定。

## 6. 選択の検証と値取得

### v4 で承認された実行時の選択

`catalog.Prepare(params FieldSelection[] selections)` が入力から独立した `PreparedFieldSelection<TSource>` を返す。各選択は FieldReference と、繰り返しごとの ElementSelector を外側から並べた ElementSelectors を持つ。入力の評価は Read / Inspect / CompareStructure を呼ぶたびに開始する。既存の CatalogPlan、単一の遅延評価と比較処理を利用する。

`Read(source)` は選択順に `IEnumerable<FieldValue>` を返す。各結果に元の選択と到達したパスがある。Present は値が null の場合を含む Scalar と辞書キーかどうかを持つ。特定の位置やキーの欠損は Missing、途中の null は NullAncestor。All で空なら結果 0 件。`CompareStructure(before, after)` は選択範囲の Comparison を返す。キー定義だけを選ぶと辞書の照合規則で増減を比較する。値も選んだ同じエントリは元の変更を一度だけ数える。[使用例](usage.md#項目の選択と値取得)を参照。

### 条件による要素の絞り込み

「名前に Pump が含まれる行の金額」のように、判定に使う項目と取得する項目を分ける。入力ごとに必要になった要素から条件を評価し、一致した要素だけを元の位置またはキーで返す。条件に一致しない場合は結果 0 件。指定キーの欠損とは区別する。

判定に使う単一値は対象の繰り返しに所属すること。さらに内側の繰り返しを暗黙に集約しない。判定項目の値が null の場合と、途中の親が null で判定項目に到達できない場合を区別する。前者は値を判定関数に渡し、後者は対象外とする。辞書のキーを使う場合は実際のキーで判定する。条件と結果で同じ評価を共有し、判定関数の例外を含めて再列挙や並行列挙で再実行しない。実行時の関数を永続形式には含めない。

比較は変更前後の一方でも条件に一致すれば、対応する両側の行を比較する。例として ID が同じ行の名前が Pump A から Valve A に変わり、金額が 100 から 120 に変わった場合、Pump を含む名前で選択した金額は 100 から 120 への変更になる。名前だけが変わり金額が変わらなければ、金額の差分はない。片側にしか存在しない行は、その行が一致した場合だけ追加・削除に含める。キー付きの要素は実効キーの比較規則、位置照合の列は元の位置を使う。読み取りは単独の入力に条件を適用する。

`ElementSelector.Where<TValue>(scope, field, predicate)` は判定項目の宣言型の値を使う。`ElementSelector.WhereDisplayValue(scope, field, context, predicate, presentation)` は指定した表示設定を既存の Presentation で解決した文字列を使う。元の比較用 ID・キー・値の等価性は変えない。表示の翻訳・書式設定によって対象行は変わり得る。検索用の条件は元の型または表示値を明示的に選ぶ。[具体例](usage.md#表示文字列や元の値で要素を絞り込む)を参照。

### 保存用データと検証

[ピーク面積レポート](../examples/PeakReport/Program.cs) で利用手順を確認する。ライブラリが版付きデータの変換と検証を提供し、保存媒体と未知のデータの保持はアプリが担う。

- FieldSelectionSnapshot の版 1 は SavedFieldSelection の順序と対象の FieldReference を維持する。SavedFieldSelection.ElementSelectors は各繰り返しの完全修飾参照を含む SavedElementSelector を外側から順に保持する。SavedRepeatKind は All = 1、ByIndex = 2、ByKey = 3。Index は ByIndex の場合のみ、Key は ByKey の場合のみ指定する。
- CatalogKeyToken は CodecId、Version、Payload を持つ。標準方式の版は 1。string は文字列そのもの、guid は D 形式、int8 / uint8 / int16 / uint16 / int32 / uint32 / int64 / uint64 は InvariantCulture の十進表記で書き出す。照合には実データ側の規則を使う。null キー、未対応型、実行時の条件関数があれば Export は NotSupportedException を返す。実行時に選択できる範囲は変更しない。
- 文字列キーと識別子（カタログ、項目、繰り返し範囲）は正しい UTF-16 を正規化せず保存する。孤立サロゲートは Export で NotSupportedException、Restore で該当する選択のエラーになる。実行時の ByKey では選択できる。文字列の参照同一性は保存できない。同じ文字列の重複指定は Prepare で拒否する。
- 版と空設定を先に検証する。未知の項目、繰り返しの数・順序・指定方法の不一致、キーの型・版・表現、静的な選択の重複などがあれば、項目ごとの最初の不備をまとめて FieldSelectionRestoreException で返し、実行を許さない。実データのキー比較規則に依存する重複は評価時に検出する。数値の単位や意味の変更には別に世代間の契約検査が必要。
- 選択の復元で取得済みの値は再利用しない。デコードしたキーと選択の定義を再利用し、値の評価は入力ごとに行う。

### 初期検証の履歴

- #154（CI成功）: 既存Generatorでの論理View/計算値比較、手書き定義fixtureからの一回だけのキーdecode、Dictionaryの実Comparerによるlookup、未選択Getterの回避、未知参照と欠損の区別。
- #155（CI成功）: 既存生成済みスキーマに内部記述子を追加し、値なしに宣言メンバー・Scalar/Object・4種類のコレクションの種別/要素型/キー型を探索。テスト用Reflectionでprivate生成領域を参照した限定PoC。実際の自動カタログ生成、動的InspectionConfiguration・Nullable/Flags/再帰・Reflection経路は未検証。
- #156（CI成功）: 手書きの二階層選択計画（外側Map ByKey、内側KeyedSequence ByKey/All）、型付き要素mapper、null/欠損/空、訪問scopeの重複キー拒否と、明示的に組み立てた論理Viewの変更/追加/順序変更のGenerator/Reflection/実体化比較の一致。汎用合成・外側All・任意ネスト・遅延比較/性能は未実証。キー一意性を保証するため訪問済みKeyedSequenceは全キー走査が必要になる場合がある。値Getterの枝刈りとキー/入力検証の省略は区別する。

## 7. 永続互換性

v4.0 の保証は[版付きの選択データとその検証](#保存用データと検証)まで。以下の全項目の manifest は設計候補。現行の API で行う検査は [利用側の互換性確認](catalog-compatibility-review.md) を参照。

ライブラリの参照フォーマット版とアプリのCatalog契約版を独立。公開契約manifestは決定的、実データなしで生成。CatalogId、FieldReference、種別、安定型/nullability/欠損、繰り返しscope・キー型/codec/比較契約ID/版、必要な意味契約/単位、alias/廃止情報。親関係は動的Group選択/繰り返しの契約に関係する場合に評価。表示名や元パスはIDではない。CLR型名だけを長期型識別にしない。
- 新規フィールド追加は固定選択を変えない。改名/親移動/マッピング移動は同一ID・同一型/意味/scopeを維持する場合に互換。型/意味/単位/単一↔繰り返し/キー契約変更、削除、ID変更は破壊候補。aliasは一意・非循環・互換対象、旧ID再利用禁止。
- 未知ID、未知scope/codec/選択tag、無効設定、実データ欠損、非表示、nullを区別。未知を黙殺しない。正式出力は未解決参照を既定拒否、既知部分プレビューは明示操作。理解不能な版の上書き禁止または未知内容を保持できるアプリ保存契約。新Catalogの新規項目が旧固定選択にないことはエラーでない。
- 単体宣言の不正は生成診断。公開済み過去manifestとの比較はまずテスト時検証、必要に応じAdditionalFiles/Analyzer等によるビルドゲート。公開済み契約をソース管理し通常ビルドで自動上書きしない。全サポート旧版のfixtureを保持し移行をテスト。具体manifest API/形式はキー契約確定後。
- #157 永続化PoC（CI成功、48676983470）: 型付きIDと参照/束縛のJSON往復、固定選択の追加耐性、表示名・マッピング変更、型/nullability/scope/codec/比較契約変更・削除・未知版・未知参照の拒否をテスト。JSON形状は試験用で公開契約ではない。alias/移行、自動manifest生成、未知payloadを保持する編集、一般codec、AOTは未検証。
- 任意Getter/計算式/Comparerの意味的等価性は静的解析・manifestだけで証明不能。アプリが明示する意味契約と回帰fixture。ライブラリのAPI互換性検証とは別。

### 互換性ゲートの運用候補

1. アプリのリリース時に、実効Catalogからデータ非依存のManifestを出力し、公開版ごとにソース管理する。通常のビルド/テストでbaselineを再生成・上書きしない。
2. 開発中の現行Manifestを、サポートするすべての固定baselineに対して検証する。未知版・不正Manifest、旧ID欠落、基本値/格納nullability・variant・意味ID・単位ID・反復scope/キー契約の差を明示的に診断する。固定葉選択の追加は許容する。
3. 改名時は旧IDを固定する。既存InspectionIdは同一の親経路での改名に有効。親移動に対応する絶対FieldId、廃止ID履歴/再利用禁止、alias/明示移行、Group契約、生成時診断は後続。未知IDを表示名などから推測して読み替えない。
4. 保存済み参照の実行fixtureも別途保持し、キーcodec/Comparer・値取得結果を検証する。意味ID/単位IDをアプリが正しく管理することが前提。Getter式・Comparer実装の意味変化をIDだけで自動証明できない。
5. 最初はテスト時の互換性ゲートを提供する。生成経路でもコンパイル時には把握できない動的合成・設定・Reflectionがあるため、Analyzerだけで完全な互換性保証を主張しない。公開Manifest型/永続形式/エラー診断はAPIレビュー対象。

製品内部の検証候補: 固定JSON baselineの版付き読み書き、決定的なID順、未知版/不明property/不整合scopeの拒否、既存InspectionIdによる改名と追加耐性、旧キーtokenの再解決、意味/単位/キー契約変更の検出を両経路で検証する。現行fixtureは公開済みアプリ契約を模したテスト用であり、v4の公開永続形式を確定しない。

## 8. Presentationとプレースホルダー

既存PresentationResource/Key、IPresentationFormatter<T>、PresentationConfiguration、Culture/UICulture、Flattenと#137のRenderLabels/PathFormatを再利用する。共通ラベル/パス名、Enum/コード値の明示翻訳、グループ・列・状態ラベル、区切りをローカライズ。通常のユーザー入力文字列は翻訳しない。リソース名前空間とfallback、未知キーの診断を維持。FieldReferenceで指定する型付きFormatterの最小拡張（候補: ForField<TValue>(FieldReference).Formatter(...)）を検討。既存型/メンバー/元パス指定との優先順位、型不一致、null返却の既定fallbackを明確化。文字列コード値のUICulture依存変換を数値CultureのFormatterと区別できる設計。値取得前の型検証を可能にする。選択外/非表示の不要評価を避ける。
丸め・桁数・グループ継承・書式設定の永続化はアプリが実効Formatterへ変換する。専用NumericFormat/Fixed/FollowDefaults/Formatter registryは導入しない。レポートと差分に同じ実効Formatterを渡すことを既定とし、元値と等価性を変えずDisplayCollisionを保持。
プレースホルダーはアプリ管理のグローバル一意ID（UUID等）と人間用別名、FieldReference+scope束縛、取得対象（Name/Value/Before/After/Change/部分木）、アプリ書式設定の対応。Field IDと配置IDを分離。同一Fieldの複数配置と同一Placeholderの複数参照可。同ID異定義を拒否。単一値と複数値/部分木を区別。ライブラリは参照解決・値/書式/差分取得と検証を提供し、テンプレート構文や配置・マクロ実行は提供しない。新規Placeholder型の必要性は実装例から判断。

### 基本型と実行時値バリアント（#193、R10）

数値が基本の分析結果でも、N.D.、N/A、計算エラー、任意の代替文字列を返すことがある。基本型をobject/stringに広げない。通常のT型フィールドはそのまま利用できる。標準の [ReportValue<T>](../src/StructuralInspection/ReportValue.cs) は Value(T)、Text(string)、Unavailable(code)、Error(code, detail) の4状態に閉じる。既存の独自型は WithVariant で基本値を宣言できる。[計測帳票のコード](../examples/MeasurementReport/Program.cs) と [利用ガイド](usage.md#数値と測定不能を同じ列に表示する) を参照。FieldValue は項目への到達結果を示す。

- 静的定義は基本型Tと宣言/格納型を区別する。通常Tと直和を同じ基本型としてUIから扱える。IsNumeric等の静的メタデータで数値書式設定の対象をデータ取得前に判定する。整数/浮動小数点/decimal/nullable/enumの境界、独自数値型の拡張を検証。数値型と丸め対応可否は同義ではなく、具体書式・有効数字・小数桁設定の責務はアプリ側。
- ReportValue<double>のValue(123.456)にだけdouble Formatterを適用し、Text("N.D.")、Unavailable("NotApplicable")、Error("CalculationFailed",...)には別経路を適用。コード翻訳は明示的なPresentationResource等で、任意文字列は勝手に翻訳しない。エラー詳細はデータであり、Getter例外を暗黙に捕捉してError値へ変換しない。
- 直和は一つの論理Scalarとして比較し、基本値は型付きComparer、バリアント間は区別、同一バリアントは明示payload契約で比較する。数値と同じ文字列、Unavailableと同じ文字列、ErrorとTextは異なる。実データ欠損/Missing、NullAncestor、存在するnull、Unavailable、Errorは別。丸め後に同じ値を表示しても元差分を維持し、DisplayCollisionを検出する。
- Manifestに基本値型/nullableと許容バリアントの安定契約を追加。バリアント追加を自動的に互換とみなさず、固定選択・値消費者の両面で検証。既存ドメイン独自型との接続は型付きView・既存Scalar/Presentationの再利用を優先し、全フィールドのラッピングは強制しない。
- 受入: 生成/Reflectionの静的メタデータ一致、基本値・各状態・null/欠損の比較、独自Comparer、型付きFormatterの非数値バリアント非呼出、ローカライズ・表示衝突、未選択Getter非評価、値キャッシュ・差分/Projection共有、Manifest互換性、通常Tの性能退行回避。具体公開型名・バリアント構成・拡張APIは実証後のレビューで確定。

## 9. 内部設計・PoC

2026-12-11 更新: #167（CI成功）で実生成スキーマのmetadataから自動ID、親先行定義、繰り返しscope、Mapキー定義を構築し、strict UTF-8 percent encoding、重複・再帰拒否を試験。正式な明示ID・生成entry point・構成済みスキーマ・再帰方針は未確定。#169/#170（CI成功）で既存型付きgetter/ScalarEquals/Scalar node生成の再利用と生値キャッシュの有効性を限定flat rowで検証。#171は実効生成planと汎用Lazy Inspection/Compareの統合試験（CI未確定）。Catalogの準備済み選択は独自の評価エンジンを構築せず、この実効スキーマと値取得・identity cacheを共用する設計を第一候補とする。

既存GeneratedSchema<T>/GeneratedMember<T>は型付きgetter/schemaを保持するが、collection binder等のメタデータ分離は未実証。新規公開DSLを先行せず、宣言メタデータと値評価の分離、直接/独立/拡張Viewで共通の内部定義、ID索引・親子・scopeの検証、選択計画（prefix等）、遅延Getter/既存比較/Presentationの再利用を試す。内部索引・キャッシュ・型消去アクセサーを公開しない。Getterの安定性/純粋性、immutable、例外時期、元データ保持寿命、反復評価・並行、循環/重複キーの妥当性を規定。View生成が全計算/全コピーしない前提。全件比較には選択外値も必要な場合があり、任意計算/集計をLazy化だけで省略できない。v3既存リリースのmaterialized契約は維持。v4はimmutable入力・メモ化Lazy Inspection一本化を基本とし、Compare一本化は#96で承認され、#178/#179でmainに統合済み。
検証: 直接/独立/拡張、旧設定と新catalog、未知ID/版、日英独、同名ラベル、特殊文字、繰り返し/ネスト/null/空/欠損、キーの型/Comparer/codec、計算の相殺、型不一致、Reflectionと低コストな範囲のAOT、getter/formatter呼出数、初期/部分/全件/反復/保持メモリ。#96で全体走査強制の箇所を調べる。

### 統合検証結果（2026-12-11、#175）

- 48716039413までの必須CI成功。実効Plan由来の静的葉定義・準備済み選択を生成/Reflectionで共通化。元Lazy InspectionのメンバーID・キー索引・Scalarノードを共有し、論理比較は選択済み部分木を既存比較/Projectionへ渡す。元ドメイン比較のChangeと別の集合で、選択外をHiddenとみなさない。複数選択の共通prefix、Allと具体指定の重複、実Comparerで同値のキー選択重複を検証。
- 48715181587の増分GC保持量概算（8192 flat rows、入力は共通に保持）: 無変更Eager 7.14 MB / Lazy 0.339 MB、全変更7.54 MB / 3.11 MB、初期化1.27 KB、先頭差分短絡16.4 KB。キャッシュ済み8192イベント実走査17.05 µs/32 B/Getter0。単一fixtureであり、密差分初回・先頭Anyの速度劣化、キー付き/混合構造の保持量は別評価。厳密プロファイリングではない。
- 7798cb74、5779f302、7ca27f9a（必須CI成功）: 固定ByIndex選択は元位置を保持する疎な論理Sequence内部表現で照合し、通常のSequence構築は連続Index契約を維持。キー付き部分集合でも元位置を保持。Mapの論理entryはキーk・値eの合成メンバーを持つ（候補、ドメインPathとは区別）。値ノードのsegmentだけを変更する浅いコピーは許容、下位ノード/評価結果を共有する。TryGetNodeは実キー/元位置/メンバーIDでアクセスし選択外の値を評価しない。
- 未解決: Mapの論理k/eと既存AsEntriesの表示重複防止、元Pathと論理Pathの明示的な由来、Field ID Formatter、完全修飾IDと独立/要素View合成、再帰/Nullable/Flags、永続codec/manifest、複数選択の欠損診断・順序・静的検証。現状の内部実装は製品APIではなく、公開契約はレビューで確定。#175はmainへ直接マージしない。
- 次の製品化では既存の比較・投影契約を保持する最小内部構成を抽出し、独立試験用の旧比較エンジン・重複fixtureを製品コードに持ち込まない。既存v3資産の変更・v4公開を行わない。

### 製品実装への移行

- #178/#179: v4.0.0-alpha.1のLazy Inspection/Compareをmainへ統合。型付き位置・キー・Scalar比較と共有キャッシュ。#180で旧直接比較カーネルを撤去。全必須CI成功。
- #181: 実効生成/Reflection planのmetadataから葉・scopeをコンパイルする内部CatalogPlanと、入力ごとのLazy sessionを接続。準備済み選択は同一planのsessionに限定し、別plan/任意rootの混用を拒否する。ドメイン比較と選択取得は同一root・値・キー索引を共有。Mapキーは元パスとroleで区別する。Mapキーの合成Scalarは元値の再取得を伴わない。All/ByIndex/ByKey、欠損/null ancestor、不正scope、設定による形状変更をテスト。全必須CI成功・main統合済み。
- #183 選択済み論理部分木比較、#189 Nullable構造、#191 永続キー参照、#192 実効CatalogのManifest候補は必須CI成功・main統合済み。
- #195（CI成功、48776489587、未マージ）: アプリ所有atomic直和の比較・型付きComparer・表示衝突・6状態・ノード共有を両経路で検証。
- #196（CI成功、48776826628）: 通常Scalarのデータ取得前の数値型分類をmain統合。#197（CI成功、48777542541）: 内部Manifestへ順序独立の許容バリアント意味契約を追加、main統合。基本型/nullable/許容バリアント変更を保守的に検出する（最終公開互換性ポリシーではない）。
- #198（CI成功、48779127384、未マージ）: 独自ドメイン型の明示adapterを生成/Reflectionの実効Catalogへ接続し、格納型・基本型・数値カテゴリの静的取得、Manifest自動接続、既存Presentationの型付き基本値Formatterへの合成を検証。6状態の比較、表示衝突、Getter例外、数値Formatterのfallbackを確認。型単位登録/Mapキー除外/契約優先は検証用。公開型や登録APIは未確定。
- #200/#202（必須CI成功・main統合）: 基本値/格納値null許容性を分離し、Field ID単位の型付き静的基本型・格納型・Manifest契約を接続。不正bindingは取得前に拒否。
- #203（必須CI成功、48790632372、main統合）: Field ID単位の型付きFormatter、Culture/UICulture、Value(null)/格納null、表示衝突・既存Presentationの再利用。Mapキーと独立由来の表示、公開優先順位は別レビュー。
- #204（必須CI成功、48790841002、main統合）: 型付き入力mapperによる独立Viewを同じCatalogPlanへ接続。mapperは評価session内でメモ化し、選択・比較・Projectionが同じ値を共有。元ドメイン比較と論理比較を混同しない。
- 独立namespace合成の製品内部候補: 同一入力型のCatalogPlanを決定的なnamespace順に構成し、Field/Scopeを完全修飾する。各componentをLazy rootとしてmountし、非選択componentのmapperを実行しない。既存比較・選択・Field Formatter・Manifestを共用。完全修飾参照の内部文字列encodingと合成rootのPathは公開永続契約ではない。既存Groupへの配置、要素拡張・キー索引共有、独立した元Path/論理Pathは別工程。CI未確認。
- #204〜#237 で独立 View、既存 Group・要素への合成、明示 ID、Manifest、型付き Comparer を内部に統合。#240 で値バリアントから Markdown と HTML までを検証した。進捗は #150 に集約する。
- 複数選択の検証は入力から独立させる。同じ項目の異なるキーがどちらも欠損すると取得できた親 Path が同じになる。選択順と各結果の対応を保ち、Path だけで選択を特定しない。キー索引や Getter は入力ごとの遅延評価に残す。Map キーと値は同じ元 Path を使い、役割で区別する。キーだけを選んだ場合はキーを Scalar として比較し、AsEntries はキーの行を一度だけ出力する。


## 10. レビュー順・完了条件

1. #239 と #242 で完全修飾 ID、生成・Reflection による定義取得と検索、自動 ID と明示固定を実装。
2. 繰り返し定義・束縛・キーcodec・要素拡張・欠損のAPI（現在レビュー案）。
3. 永続参照/manifest/互換性ゲート・旧版fixture。
4. 既存の View・Lazy 取得・論理比較の実装を再利用し、公開契約と実パッケージの利用例を検証する。
5. #193 基本型・値バリアントと数値書式、選択Projection・Field ID Formatter・共通表示名/パス・個別値取得。
6. Renderer統合と実パッケージ互換性/品質監査。
未決事項: 型/codec識別、再帰/flags/mapキー/合成行、グループ選択の動的範囲、要素mapper署名、論理比較と元比較の関連表示、選択と既存Projection規則、設定の一括診断、manifest具体形式。大規模な新規公開面を確定しない。v4.0を次期安定版とし、実装範囲・リリース時期はPoC/レビュー後。#137の既存Renderer契約は別文書で維持し、統合時の変更が必要なら明示レビュー。
