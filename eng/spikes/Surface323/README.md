# カタログに View を追加する名前を一つにできるか

**提案**　測定全体の集計と、ピークごとの補正を同じ `Extend` で書く。2 引数と 3 引数で対象を区別する。次の例は [実行コード](Probe.cs) の `ExtendElement` を改名した場合の呼び出し。

```csharp
var combined = runs
    .Extend(summary, run => new Summary(run.Peaks.Count))
    .Extend(peaks.Reference, correction, (Peak peak) => new Correction(peak.Area * 2));

var selected = combined.Prepare(Summary.Fields.Count,
    new FieldSelection(Correction.Fields.Result.Reference, ElementSelector.ByKey(peaks.Reference, 1)));
```

測定全体に件数を一つ追加し、各ピークの下に補正値を追加する。ピークが 1 件から 2 件へ増え、ID 1 が並び替わって面積が 4 から 9 に変わると、保存・復元後の選択から件数 2 と補正値 18 を取得する。比較では 2 件の変更になる。

## 検証結果

対象は `767dc31f4674c0b15b0dd2b82df1963d8dfe37d0` の 4.0.0-alpha.1。現行版と、FieldCatalog.cs の `ExtendElement` を `Extend` に置換した版を一時作業ツリーで個別に pack した。両方とも Linux x64、SDK 11.0.101、Release、警告はエラー扱い。実行環境は .NET 10.0.16 と 11.0.1。

|独立したパッケージ利用コード|確認した操作|結果|
|---|---|---|
|ViewComparison|ルートの View と独立 View|両版・両環境で成功|
|PeakReport|宣言型の要素 View、保存、差分、帳票|同上|
|DynamicReport|実行時の列定義、同一型への変換、欠損|同上|
|Probe|同じ式での両操作、復元、型違いの拒否|同上|

全 16 実行でプログラム内の検査が通り、同じ実行環境の両版で標準出力がバイト単位で一致した。要素型を誤って `(Run run)` と明示した例は、どちらの版も合成時に引数 `scope` の ArgumentException。動的な参照を受け取るため、要素型の一致は実行時に確認する。

追加の誤用 3 例は net10.0 向けのコンパイルで同じ位置に同じ診断が出た。[記録](results.txt)を参照。

- 要素の引数型を省略したラムダは CS0411。FieldReference に要素型は含まれない。
- 変換結果の型を取り違えた場合も CS0411。
- 入力全体の変換でピークの型を明示した場合は CS1661 と CS1678。

### 何を統合するか

名前を一つ減らせる。メソッドと公開型の数は変わらない。2 引数では入力全体の型が決まっており、3 引数では要素型を別に受け取る。引数を省略可能にした単一シグネチャにすると、通常のラムダの型推論か入力の型安全性を失う。ルートでは名前空間を追加し、要素では元のキー照合を維持するため、内部処理は引き続き異なる。

改名した場合は利用側の呼び出しを直して再ビルドする。Reflection の `GetMethod("Extend")` は複数の候補があるので引数などによる絞り込みが必要になる。将来、既存の単一グループ直下への配置も許す場合は、同じ 3 引数だけで繰り返し要素への配置と区別できるか再検討する。

## ほかに整理できる公開面

以下は [公開型の用途](../../../docs/public-api-use-cases.md) と実装に基づく評価。上記のパッケージ試験では変更していない。

|優先|候補|判断と影響|
|---|---|---|
|高|ComparisonValueLayout の Inline と SideBySide|どちらもデータを持たず、TableRenderer が二択を読む。[比較行の順序](../../../src/StructuralInspection/V3/ProjectionTraversal.cs) と同じ enum なら公開 3 型を 1 型にできる。未定義値を検証する必要があり、将来モード別の設定を持たせにくくなる。既に合意した直和型の変更には判断が必要。RenderLayout と SubtreeExpansion は個別の深度などを持つので維持する。|
|中|WithComparer と WithVariantComparer、FieldFormat.For と Variant|それぞれ引数の数で改名は可能。異なる状態の間は常に区別する比較と、格納値全体の比較を区別するため、現状は明示名を推奨。WithVariant は基本値の取り出しだけを指定する。|
|低|HtmlRendering と MarkdownRendering|拡張メソッドの格納型をまとめても呼び出し側のコード量は変わらない。静的呼び出しやバイナリの変更に見合う利点が小さい。|

次の分離は維持する。

- 単独の MapSource は入力型を置き換える。元の項目も残す Extend とは、結果のカタログに残る項目が異なる。
- ScalarField はそのまま選べる。FieldColumn は All などの範囲指定が必要で、Where で別の一覧の列を渡す誤用もコンパイル時に防ぐ。
- FieldSelection は任意の述語を含み得る。保存する選択は版とキーのデータを持ち、述語を保存しない。復元時の一括検証にこの境界が要る。
- Read は選択順に欠損と途中の null を区別する。Inspect は実在する構造を投影や帳票に渡す。ReportValue の測定不能やエラーは取得できた値の状態で、行の欠損とは異なる。

## 再現

リポジトリのルートで `python3 eng/spikes/Surface323/measure.py` を実行する。製品の依存関係の復元に専用の設定が必要なら `--configfile` で指定する。利用側は一時ディレクトリの各パッケージだけを参照する。パッケージの配布はしない。実験用の置換は一時ディレクトリで完結し、製品コードには反映しない。
