# 検査・比較の開始方法（Source Generator / Reflection）

## 実行経路の選択

| 条件 | 選択 |
| --- | --- |
| モデルまたは外側ルートに属性を付けられる | Source Generator（第一選択） |
| モデルを変更できず生成対象のルートも宣言しない、生成コードに依存しない利用 | 明示的 ReflectionInspection |
| Native AOT / trimming が必要 | Source Generator |

どちらの経路も宣言型に基づく Inspect / Diff / Compare を提供し、結果型、比較設定、投影、表示を共通に利用する。Reflection も正式な選択肢であり GenerateInspection 属性は不要。属性が既に付いている場合も、対応する比較・投影・表示の宣言は利用できる。生成経路から暗黙に Reflection へ切り替わることはない。

## 入力と対応範囲

入力は不変・非循環。Getter、Comparer、キーセレクターは安定し副作用がないこと。宣言型の public 読み取り可能なインスタンスプロパティ・フィールドが対象。対応する class / struct / interface、既知 Scalar、Nullable、enum / Flags、1次元配列と対応する読み取り専用シーケンス・辞書・集合を構造化する。多次元配列、未知の Map/Set 比較ポリシー、任意の実行時派生型への自動展開、循環参照は対象外。非対応のモデルは明示的に失敗する。入力オブジェクトの深いコピーや変更監視は行わない。

## API

生成経路はルートに `[GenerateInspection]` を付け、`using StructuralInspection;`。到達する子型へ一律に属性を付ける必要はない。共通インターフェースや partial 宣言は不要。Generator は NuGet に同梱される。

| 生成経路 | Reflection 経路 | 結果 |
| --- | --- | --- |
| value.Inspect(options) | ReflectionInspection.Inspect<T>(value, options) | InspectionNode |
| before.Diff(after, options) | ReflectionInspection.Diff<T>(before, after, options) | IEnumerable<Change> |
| before.Compare(after, options) | ReflectionInspection.Compare<T>(before, after, options) | Comparison |

options は省略可能。明示指定する T は比較したい宣言型。左右は同じ宣言型・比較設定で評価する。取得済みの左右ルートも Diff / Compare 可能。Inspect は元ツリーを実体化し、Diff は遅延列挙（Any / Take で短絡、再列挙は入力再評価）、Compare は左右の元ツリーと差分を保持する。キー付き比較では初回の差分より前にキー照合の準備が必要。列挙中に例外が発生し得る。

各経路の実装例は [source-generator.md](source-generator.md) または [reflection.md](reflection.md) のうち、選んだ経路だけを参照する。比較設定は [inspection.md](inspection.md)、結果の利用は [results.md](results.md)。生成コード専用の StructuralInspection.Generated の GeneratedSchema / GeneratedShapes / GeneratedMember および InspectionRuntime を利用側から直接構築・呼出ししない。
