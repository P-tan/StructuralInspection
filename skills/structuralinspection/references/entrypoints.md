# 検査・比較の開始方法（Source Generator / Reflection）

## 実行経路の選択

| 条件 | 選択 |
| --- | --- |
| モデルまたは外側ルートに属性を付けられる | Source Generator（第一選択） |
| モデルを変更できず生成対象のルートも宣言しない、生成コードに依存しない利用 | 明示的 ReflectionInspection |
| Native AOT / trimming が必要 | Source Generator |

どちらの経路も宣言型に基づく Inspect / CompareStructure を提供し、結果型、比較設定、投影、表示を共通に利用する。Reflection も正式な選択肢であり GenerateInspection 属性は不要。属性が既に付いている場合も、対応する比較・投影・表示の宣言は利用できる。生成経路から暗黙に Reflection へ切り替わることはない。

## 比較対象の選び方

- モデル全体を扱うならそのまま Inspect / CompareStructure を呼ぶ。
- 固定の計算列は View 型で宣言し、MapSource で入力に接続する。元の項目も残すなら Extend を使う。
- 実行時に列が決まるなら FieldCatalog<T>.Define に型付きの取得処理を渡す。引数順は `Field(id, getter, culture => 表示名)`。表示名は CultureInfo を受け取る関数で指定し、省略できる。[計算列の例](results.md#動的な列と逆引き)を参照。
- カタログの Prepare で比較する項目を決める。結果の見せ方だけを変える場合は Project を使う。

## 入力を開く前の項目選択

- ツリーの最上位は `catalog.GetChildren()`、項目を開いたときは `catalog.GetChildren(field.Reference)` で直下だけを表示する。親の定義は `catalog.GetParent(field.Reference)`、最上位なら null。祖先は `catalog.GetAncestors(field.Reference)` で直近の親から順に取得する。自身を含めた表示経路は `catalog.GetAncestors(field.Reference).Reverse().Append(field)`。未知の参照は 4 操作とも呼び出し時に `ArgumentException`。未検証の参照には先に TryGetField を使う。
- オブジェクトのリストでは `catalog.GetChildren(peaks.Reference)` で要素の `Group` を取得し、その直下で葉 `area` を選ぶ。全件なら `var selected = catalog.Prepare(new FieldSelection(area.Reference, ElementSelector.All(peaks.Reference)));` とする。要素指定は繰り返しごとに外側から渡す。通常のグループは指定しない。
- 入力を開いたら `selected.Read(before)` で値、`selected.Inspect(before)` で選択ツリー、`selected.CompareStructure(before, after)` で比較結果を取得する。

## 入力と対応範囲

入力は不変・非循環。Getter、Comparer、キーセレクターは安定し副作用がないこと。宣言型の public 読み取り可能なインスタンスプロパティ・フィールドが対象。対応する class / struct / interface、既知 Scalar、Nullable、enum / Flags、1次元配列と対応する読み取り専用シーケンス・辞書・集合を構造化する。多次元配列、未知の Map/Set 比較ポリシー、任意の実行時派生型への自動展開、循環参照は対象外。非対応のモデルは明示的に失敗する。入力オブジェクトの深いコピーや変更監視は行わない。

- 生成された既定の定義は共有されるが、CreateFieldCatalog() の戻り値は毎回別。逆引きには Prepare / Restore したときの同じインスタンスを保持する。同じ設定ならカタログや準備済み選択を再利用し、変化する条件は入力として渡す。
- 既知の ID の検索は TryGetField、保存済みの選択は Restore を使う。項目の同一性は FieldDefinition.Reference で判定。全件数を仮定せず、巨大な定義に Count() / ToArray() を使わない。
- 再帰型の有限木全体にはモデルの Inspect / CompareStructure を使う。構造の深さは一覧を含めて 256 段まで。循環は到達時に失敗するため HasChanges で検証しない。生成・Reflection とも `catalog.IsRecursive` で定義の再帰を判定する。入力の循環は判定しない。
- `catalog.GetDescendants(maxDepth: 3)` は最上位から 3 段。`catalog.GetDescendants(group.Reference, maxDepth: 2)` は指定した親自身を除く直下から 2 段。親先行の深さ優先。0 は空、負数は ArgumentOutOfRangeException。指定した枝から再帰に到達するときだけ深さ必須。省略・null は呼び出し時に InvalidOperationException となるため Take で代用しない。
- 再帰部分の明示 ID の重複は構築エラー。自動 ID と GetChildren を使う。深い定義を取得できても実行上限を超える経路は Prepare / Restore で拒否される。
- 単一値の構造体 `T` を `T?` で宣言した項目は、非 null でも `T?` のままカタログの `FieldFormat.For<T?>` と `WithComparer<T?>` を使う。`Scalar.Value.GetType()` で型を推定せず、`DeclaredType` を使う。
- `OrderedDictionary<TKey,TValue>` は実行時に `KeyedSequence` として順序を比較する。キーだけを選択しても `Reordered` が生じ得る。投影は既定か `AsList` を使い、`AsEntries` は `Map` に限る。

## API

生成経路はルートに `[GenerateInspection]` を付け、`using StructuralInspection;`。到達する子型へ一律に属性を付ける必要はない。共通インターフェースや partial 宣言は不要。Generator は NuGet に同梱される。

| 生成経路 | Reflection 経路 | 結果 |
| --- | --- | --- |
| value.Inspect(options) | ReflectionInspection.Inspect<T>(value, options) | InspectionNode |
| before.CompareStructure(after, options) | ReflectionInspection.CompareStructure<T>(before, after, options) | Comparison |

options は省略可能。明示指定する T は比較したい宣言型。左右は同じ宣言型・比較設定で評価する。取得済みの左右ルートは `beforeRoot.CompareStructure(afterRoot)` で比較する。戻り値は `Comparison`。モデルや標準の順序比較メソッド `Compare` とは区別する。Inspect はメモ化された遅延ツリーを返し、CompareStructure は左右の元ツリーと差分を共有する。HasChanges は最初の差分まで短絡し、Changes の部分列挙・再列挙は評価済みノードと差分を再利用する。キー付き比較はキー照合の準備が必要であり、非インデックス型の元コレクションは一度列挙・破棄して保持する。入力は評価完了まで不変でなければならない。評価中に発生する例外もメモ化する。

各経路の実装例は [source-generator.md](source-generator.md) または [reflection.md](reflection.md) のうち、選んだ経路だけを参照する。比較設定は [inspection.md](inspection.md)、結果の利用は [results.md](results.md)。生成コード専用の StructuralInspection.Generated の GeneratedSchema / GeneratedSchemaFactory / GeneratedMember および InspectionRuntime を利用側から直接構築・呼出ししない。
