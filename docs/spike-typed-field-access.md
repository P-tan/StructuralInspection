# 生成した型付き Field は帳票の実装を簡単にするか

[A の改善案とソース生成の費用を検証した追試](spike-typed-field-cost.md) を参照。以下は初回の比較。

[#285](https://github.com/P-tan/StructuralInspection/issues/285) の実験。基準は main `8f5ff2b`、4.0.0-alpha.1。以下の API は試作で、公開契約に含めない。

**結論**　列名・キー型・値型の取り違えをビルド時に検出できた。3 帳票の合計はどの案も 136 行。差がついたのは記述量より型検査の範囲だった。行から直接選ぶ案は追加の公開型を伴い、今回の 3 例では列を選ぶ案に対して 14 文字しか減らなかった。

## ピーク ID 7 の面積と補正後面積を比較する

[現行の PeakReport](../examples/PeakReport/Program.cs) では値の出所が 2 つある。面積は元モデル、補正後面積は行に追加した View にある。どちらも同じ ID の行を追跡する。

```csharp
var peaks = new FieldReference(methods.Id, new("peaks"));
var catalog = methods.ExtendElement(peaks, calculated, (Peak peak) => new PeakResult(peak));
var area = new FieldReference(methods.Id, new("area"));
var corrected = new FieldReference(calculated.Id, new("corrected-area"));
var row = RepeatBinding.ByKey(peaks, 7);
var selected = catalog.Prepare(new FieldSelection(area, row), new FieldSelection(corrected, row));
```

### A　列に行の選択を渡す（Compact）

```csharp
var peaks = Method.Fields.Peaks;
var catalog = methods.ExtendElement(peaks.Reference, calculated, (Peak peak) => new PeakResult(peak));
var row = peaks.ByKey(7);
var corrected = PeakResult.Fields.CorrectedArea;
var selected = catalog.Prepare(peaks.Area.Select(row), corrected.Select(row));
```

`row` は既存の RepeatBinding。元の列と追加した列に同じ操作を使える。どの行にどの列を組み合わせられるかは Prepare が検証する。

### B　行から列をたどる（Bound）

```csharp
var peaks = Method.Fields.Peaks;
var catalog = methods.ExtendElement(peaks.Reference, calculated, (Peak peak) => new PeakResult(peak));
var row = peaks.ByKey(7);
var corrected = PeakResult.Fields.CorrectedArea;
var selected = catalog.Prepare(row.Area, corrected.Select(row.Binding));
```

元の列は `Method.Fields.Peaks.ByKey(7).Area` と書ける。実行時に追加する列は生成時に決まらないため `row.Binding` を取り出す。[両案の実行例](../eng/spikes/TypedFields/PeakReport.cs) は選択を JSON で往復し、行が移動しても補正後面積の変更 1 件を検出する。

## 他の帳票ではどう変わるか

| 利用場面 | 現行 | A | B |
|---|---|---|---|
| [測定値](../eng/spikes/TypedFields/MeasurementReport.cs)の全行 | `new FieldSelection(area, RepeatBinding.All(rows))` | `area.Select(rows.All())` | `rows.All().Area` |
| 同じ例で「測定不能」を検索した結果 | `new FieldSelection(area, filter)` | `area.Select(filter)` | `filter.Area` |
| [装置が指定する補正列](../eng/spikes/TypedFields/DynamicReport.cs) | `new FieldSelection(corrected, RepeatBinding.ByKey(peaks, 7))` | `new FieldSelection(corrected, peaks.ByKey(7))` | `new FieldSelection(corrected, peaks.ByKey(7).Binding)` |

測定値では `ReportValue<decimal?>?` から基本型と状態を推論して `area.Variant(...)` と書けた。これは試作用の拡張メソッドで、独自バリアントには一般化していない。装置が追加する列では実行時の FieldReference と FieldFormat.For をそのまま使用。表示用の検索、比較、投影、Markdown と HTML、保存・復元の実装は既存のまま。

## 測定結果

仮説は「手入力する名前や型が減り、誤りを早期に検出できる」。採用の前提は、一般の参照と同じ出力・保存形式を維持し、利用側の簡潔さに見合う公開面に収まること。

| 帳票 | 行数 現行 / A / B | 文字数 現行 / A / B | 追加公開型 A / B | 追加プロパティ・メソッド A / B |
|---|---:|---:|---:|---:|
| PeakReport | 56 / 55 / 55 | 2,475 / 2,345 / 2,339 | 5 / 6 | 15 / 19 |
| MeasurementReport | 41 / 42 / 42 | 2,315 / 2,194 / 2,178 | 4 / 5 | 13 / 16 |
| DynamicReport | 39 / 39 / 39 | 2,151 / 2,121 / 2,129 | 4 / 5 | 13 / 16 |
| 合計 | 136 / 136 / 136 | 6,941 / 6,660 / 6,646 | — | — |

- 各 Program 全体にモデル宣言と using を含め、分岐を選択後に空行・コメント行と各行の前後の空白を除いた。実行例の標準出力を現行とバイト単位で照合し、終了コードと既存の検査も確認した。使いやすさや性能の測定ではない。
- 公開面は試作アプリごとに [Surface.cs](../eng/spikes/TypedFields/Surface.cs) で取得。共通 2 型（TypedField と ReportFormatting）を各例に含む。生成分はモデルごとに Fields が 1 型、繰り返しごとに Scope が 1 型、B ではさらに Selection が 1 型。共通型を重複して数えないよう、合計は示していない。ランタイム本体に追加した型は 0。製品化時は別アセンブリからの構築方法と公開範囲を再検討する。
- [誤用テスト](../eng/spikes/TypedFields/Negative.cs) は A が 8 件、B が共通の 8 件と行の列名の誤り 1 件を拒否。キー型、位置とキーの使い分け、列名、書式、比較関数、絞り込み、nullable の警告を行番号と診断 ID で照合した。Nullable 警告はエラーとして扱う。
- [境界テスト](../eng/spikes/TypedFields/Cases.cs) では比較 ID の UTF-8 エスケープ、親の明示 ID と子の自動 ID、比較から除外した ID でのキー照合、位置選択、null、絞り込み、論理比較の独立性を確認した。旧指定と生成指定の保存 JSON が一致し、生成・Reflection の両方で復元できた。

## 限界と判断

- **型付き参照は実効カタログの証明にはならない。** 定義からの除外、異なる繰り返しへの束縛、必要な行指定の欠落は実行時検証が必要。さらに Select で FieldSelection に変換すると値型情報が落ちる。同じカタログ ID と列 ID を持つ別の動的定義で string を int に置き換えた場合、選択が通り int が読める反例をテストに残した。保存互換性の保証範囲は広がらない。
- 対象は既定の静的スカラーと 1 段の IReadOnlyList。Map、ネストした繰り返し、再帰、構成による照合規則の変更、生成名と既存の Fields・Reference・Binding などの衝突には未対応。自動 ID の文法は試作内で再現しており、製品では二重管理を避ける必要がある。
- このブランチはマージしない。現行のまま v4.0 を進める案を推奨。固定列をコードから繰り返し指定する用途を優先するなら、A を明示的な生成オプションとして検討する。B は生成する公開型が増え、動的列や追加 View との操作に差が生じるため採用を見送る案。公開判断は未確定。

## 再実行

この spike のリポジトリルートで .NET SDK 11、.NET 10 ランタイム、Python 3 を使う。

```sh
dotnet restore eng/spikes/TypedFields/Trial.csproj --source https://api.nuget.org/v3/index.json -warnaserror
python3 eng/spikes/TypedFields/verify.py
```

`SHOW_API=1` で追加した型とメンバーの一覧も表示する。生成コードは `eng/spikes/TypedFields/obj/generated/<例>/<案>/` に出力。試作プロジェクトだけで `SI_TYPED_FIELDS` を定義し、B は `SI_BOUND_ROWS` も定義する。[生成処理](../src/StructuralInspection.Generator/TypedFieldsSpike.cs) と [試作の補助型](../eng/spikes/TypedFields/TypedField.cs) は既存の参照・選択に変換する。通常の消費側の生成入口は変更しない。
