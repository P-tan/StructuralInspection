# ID 1 のピークから面積を選ぶ

[#297](https://github.com/P-tan/StructuralInspection/issues/297) の検証。採否は未決定。製品の起点は `8eceda2`。このブランチをマージしない。

## 利用側で何が変わるか

[モデル](../eng/spikes/TreeSelection/Usage/Model/Run.cs)で `TypedFields = true` を有効にする。[別 DLL の利用例](../eng/spikes/TreeSelection/Usage/Consumer/Selections.cs)には利用者が用意する補助型や拡張メソッドはない。

```csharp
var catalog = Run.CreateFieldCatalog();
var peaks = Run.Fields.Peaks;
var large = peaks.Where(peaks.Area, area => area >= 100m);

// 現行
var one = catalog.Prepare(peaks.Area.Select(peaks.ByKey(1)));
var two = catalog.Prepare(peaks.Name.Select(large), peaks.Area.Select(large));

// 自動生成の両案
var single = catalog.Prepare(peaks.ByKey(1).Area);
var pair = catalog.Prepare(large.Name, large.Area);
```

- `peaks.Area` は面積の定義。絞り込みや書式の指定に使う。
- `peaks.ByKey(1)` は ID 1 のピークを指定する。ID を指定した後で、必要な項目を選べる。
- `peaks.ByKey(1).Area` は「ID 1 の面積を読む」という指定（`FieldSelection`）。この時点で入力は不要。`single.Read(run)` で値を取得し、`single.Compare(before, after)` で同じ指定を使い回せる。

単独の選択式は 33 → 19 文字。条件を共用する 2 項目の `catalog.Prepare(...)` は 67 → 39 文字。空白を含み、宣言と末尾のセミコロンを除く。文字数とコンパイル可否から見た評価で、操作時間や IDE の補完順位は測っていない。

## どちらを選ぶか

**v4 開発版で呼び出し側の書き換えを許容するなら専用型を推奨**。要素を指定した後の型にその要素の項目だけを生成でき、別名での import でも使える。既存の型付き呼び出しを残す必要がある場合は拡張プロパティにも利点がある。生成量を増やさず現行を維持する選択肢もある。

| [コンパイル確認](../eng/spikes/TreeSelection/Checks/Program.cs) | 専用の readonly struct | C# 14 拡張プロパティ |
|---|---|---|
| `ByKey` 等の戻り型 | 一覧ごとの専用型へ変更。呼び出し側は再ビルドが必要 | 既存の `FieldRow<TScope>` |
| 従来の `peaks.Area.Select(peaks.ByKey(1))` | CS1503。書き換えが必要 | 使用可 |
| モデルの名前空間を import せず型だけ別名で利用 | 使用可 | CS1061 |
| C# 13 でモデルを生成、または C# 13 で別 DLL の新構文を利用 | どちらも可 | どちらも不可。C# 14 が必要 |
| 要素自身に `Binding` がある場合 | SI001 | SI001 |
| モデルと同じ名前空間に `Doc_FieldSelections` がある場合 | 使用可 | `Doc` 用の生成型と衝突 |

両案で別の一覧の項目を絞り込みに渡す誤り、キーの型違い、存在しない項目、選択を数値として使う誤りをコンパイル時に検出。現行で使える `Binding` という項目名を制限するため、製品化前に衝突対策が必要。今回の範囲は既存の型付き生成と同じくルート直下の一覧のスカラー項目。`peaks.ByKey(1).Points.ByIndex(0).X` は生成しない。入れ子は従来の `FieldSelection` と外側から順に並べた `RepeatBinding` で指定する。実行時に追加した項目も `.Binding` を使える。

## 生成コードとコンパイルの負担

同じ要素型で、一覧ごとに int のキー 1 個と N 個の int 項目を宣言。数値は**現行 / 専用型 / 拡張**の順。生成量は XML コメントを含む生成テキスト全体。DLL は利用者のモデルのみ。

| 一覧数 × N | 生成 UTF-8（B） | DLL（KiB） | 追加の公開型数 | 追加の公開プロパティ数 |
|---|---:|---:|---:|---:|
| 1 × 2 | 5,567 / 6,376 / 6,302 | 7.5 / 7.5 / 8 | 0 / 1 / 3 | 0 / 4 / 3 |
| 1 × 10 | 9,363 / 11,596 / 11,522 | 10.5 / 11.5 / 12 | 0 / 1 / 3 | 0 / 12 / 11 |
| 1 × 100 | 52,207 / 70,460 / 70,386 | 48 / 53 / 57.5 | 0 / 1 / 3 | 0 / 102 / 101 |
| 1 × 500 | 243,407 / 332,860 / 332,786 | 221.5 / 245.5 / 268.5 | 0 / 1 / 3 | 0 / 502 / 501 |
| 10 × 10 | 60,222 / 82,624 / 80,903 | 30.5 / 37 / 43 | 0 / 10 / 21 | 0 / 120 / 110 |

両案とも各一覧の項目数に比例してプロパティが増える。拡張版のソース上の追加クラスはモデルごとに 1 個だが、公開メタデータにはコンパイラの生成型も含まれる。ライブラリ本体の型は増やしていない。

ローカルの .NET SDK 11.0.101、Linux x64、Roslyn 5.12、段階的コンパイル無効。各案 3 回の予熱後に順番を交替し 9 回の中央値を取った。1 × 10 の生成処理は 4.0 / 3.6 / 3.7 ms、DLL 出力は 28.6 / 36.2 / 36.2 ms。1 × 500 では生成処理が 31.9 / 29.1 / 29.5 ms、DLL 出力が 568 / 941 / 729 ms。時間は負荷や JIT に左右される。大きなモデルのコンパイル負担は増え得る。実行時の比較速度やソリューション全体のビルド時間には換算できない。

## 再現と合格条件

リポジトリ直下で `bash eng/spikes/TreeSelection/verify.sh` を実行。[測定方法](../eng/spikes/TreeSelection/Cost/README.md)・[ローカル測定値](../eng/spikes/TreeSelection/Cost/results.txt)・[実行時の検証](../eng/spikes/TreeSelection/Usage/Consumer/Program.cs)。

1. 3 方式 × .NET 10 / 11 で別 DLL からキー・全件・位置指定を使い、同じ値、差分、定義への逆引きと保存 v1 の再出力を確認する。
2. 元値の閾値をまたぐ比較、書式適用後の検索、追加項目の未選択要素の非評価と左右各 1 回の計算を確認する。
3. 上記のコンパイル可否と、全 15 条件で生成テキストと DLL の反復一致を確認する。

ローカルでは上記を確認済み。今回の追加構文による Native AOT のサイズ差、IDE 操作、既存 DLL の差し替え、任意のモデルでの衝突回避は未検証。製品化する場合は別 PR で対象 API と移行方針を決め、実パッケージ、生成診断、ドキュメントと Skill も検証する。

## 補足検証（ローカルのみ）

[PR #298](https://github.com/P-tan/StructuralInspection/pull/298) の生成器 `3475377` に対し、使い勝手とモデル移行の負担を追加で確認した。次の検査は PR の CI に含めていない。

### ドットを入力した後に何が見えるか

.NET SDK 11.0.101 に同梱された Roslyn 5.12 の CompletionService で、別 DLL を参照する C# 14 の利用者を再現。補完結果から `object` の共通メソッドを除くと次のとおり。

| 入力位置 | 現行 | 専用型・拡張 |
|---|---|---|
| `peaks.ByKey(1).` | Binding | Area, Binding, Id, Name |
| `peaks.All().` | Binding | Area, Binding, Id, Name |
| `peaks.Area.` | Format, Reference, Select, WithComparer | 同左 |

両案ともキー指定後に `Area` の候補を確定し、結果をコンパイルできた。拡張案で `using Run = Chromatography.Run;` だけがある場合、手入力では CS1061 だが、補完による編集は `using Chromatography;` も追加した。実際の IDE の設定や候補順には依存するので、全エディタでの動作は保証しない。

[補完の全記録](../eng/spikes/TreeSelection/Completion/results.txt) は `bash eng/spikes/TreeSelection/Completion/verify.sh` で再確認できる。SDK 付属の dotnet-format の DLL を検査にだけ使う。

### 既存の利用例への影響

[検査スクリプト](../eng/spikes/TreeSelection/Samples/verify.sh) は既存サンプルのコピーで新構文を試す。FieldTree で 2 か所、PeakReport で 1 か所、MeasurementReport で 2 か所を書き換え、実行時に追加した項目を扱う DynamicReport はそのまま使った。`bash eng/spikes/TreeSelection/Samples/verify.sh` を実行し、.NET 10 で 4 例 × 3 方式すべてが成功。各例の標準出力も現行と一致した。製品のサンプルと Skill は採否が決まるまで変更しない。
