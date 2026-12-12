# 固定列の型安全性とソース生成の費用

[#285](https://github.com/P-tan/StructuralInspection/issues/285) の追試。[実装 e4a1b41](https://github.com/P-tan/StructuralInspection/commit/e4a1b4132baa98d7083bbe46b6ee82907b842bd0) は #287 統合後の main ce669fa が基準。試作専用で、公開契約の決定と製品へのマージは行わない。

**判断**　静的に名前が決まっている列には [A の記法](spike-typed-field-access.md) が有用。列を持つモデルを指定し、繰り返しごとに行を区別し、使う列だけ初期化する方針を推奨する。全モデルに自動で追加すると、利用しない列にもコンパイル費用がかかり、モデルの既存メンバーと名前が衝突する。実測では準備後の比較に必要な割り当ては変わらなかった。

## 行を取り違えずにピークを選ぶ

A+（Scoped）は試作専用の `[TypedSpike.GenerateTypedFields]` を `[GenerateFieldCatalog]` と併記したモデルだけを対象にする。[帳票全体](../eng/spikes/TypedFields/PeakReport.cs) では ID 7 の面積と追加 View の補正面積を保存し、ピークの移動後も追跡する。

```csharp
var peaks = Method.Fields.Peaks;
var row = peaks.ByKey(7);
var selected = catalog.Prepare(
    peaks.Area.Select(row),
    new FieldSelection(PeakResult.Fields.CorrectedArea.Reference, row.Binding));
var comparison = selected.Compare(before, after);
```

- 同じ要素型、同じキー型でも別の一覧の行は渡せない。絞り込みの列も同じ一覧に限定。動的な追加列・View の取付先は実行時に決まるので、上の 2 列目は明示的に既存の参照と行指定へ戻す。ここでは静的な型の保証を失う。
- 生成列は選択した値の型を Prepare まで保持する。同じ ID が string から int に置き換わる例で、A は通り、A+ は入力を読む前に拒否する。型付きと通常の選択が混在する両順序でも検証した。参照型の nullable 注釈、単位や計算式の変更は CLR 型の照合だけでは分からない。
- **保存時に期待型は残らない。** 元の保存形式で同じ ID を別の型として復元できる反例を残した。名前変更時は旧 ID の明示固定で元の設定を復元でき、旧 C# プロパティへの参照はコンパイル時に失敗する。保存契約の範囲は維持する。
- [3 帳票の出力](../eng/spikes/TypedFields/verification.txt) は各方式で一致。A で 8 件、A+ で 14 件の誤用を診断した。A+ では行の取り違えや不足、列名変更などの追加ケースを検査。さらに Fields と行の Reference の衝突 2 件をモデル上で診断。対象外モデルの Fields は利用できる。継承やあらゆる生成名の衝突を網羅していない。

## どこに費用がかかるか

ローカル Linux x64、SDK 11.0.101。ビルド側は .NET 11.0.1 と Roslyn 5.12、利用側は .NET 10.0.16。以下は平坦な int 列の単一モデル。共有環境の所要時間は目安。

### 500 列の生成とコンパイル

| 条件 | 生成 UTF-8 B | 利用側 DLL B | 初回生成 ms | 無関係な編集後 ms | DLL 出力 ms |
|---|---:|---:|---:|---:|---:|
| 生成器なし | 0 | 69,120 | 0.005 | 0.0002 | 57 |
| 通常生成 | 99,558 | 165,376 | 26.6 | 24.2 | 355 |
| A | 175,589 | 227,328 | 32.9 | 26.2 | 423 |
| A+ | 193,869 | 216,064 | 31.9 | 29.0 | 554 |

[生成の測定方法](../eng/spikes/TypedFields/Cost/README.md)・[10 / 100 / 500 列の結果](../eng/spikes/TypedFields/Cost/results.txt)。15 回の中央値。DLL 出力はメモリ内コンパイルを含む独立した測定。MSBuild 全体の時間は未測定。生成器なしはモデルのコンパイル費用を示す対照で、同等の API は生成しない。A と A+ は補助型もアプリ側に含む。

A+ の入力変更なしの再実行は 0.15 ms。一方で無関係な編集後は初回に近い。現行の生成器も全ルートと CompilationProvider をまとめるため、再生成の単位は継続課題。複数プロジェクト・多数のモデルを開いた IDE の応答時間は未検証。

### 1 列目の選択とその後の再利用

| 割り当て | 手書き参照 | A | A+ |
|---|---:|---:|---:|
| 10 列から初回選択 B | 160 | 1,120 | 184 |
| 100 列から初回選択 B | 160 | 10,480 | 184 |
| 500 列から初回選択 B | 160 | 52,080 | 184 |
| 選択と Prepare B/回 | 1,888 | 1,888 | 1,928 |
| 500 列で準備後の Read B/回 | 13,552 | 13,552 | 13,552 |
| 500 列で準備後の Compare と列挙 B/回 | 30,320 | 30,320 | 30,320 |

[実行時の測定方法](../eng/spikes/TypedFields/Runtime/README.md)・[時間と割り当て](../eng/spikes/TypedFields/Runtime/results.txt)。各条件 3 プロセスの中央値。初回選択はカタログ構築を含まない。値を読むと例外になる未選択列を使い、評価しないことを確認した。A+ でも列数分の参照領域があり、繰り返しのスコープは初期化される。保持メモリや多段の繰り返しでの効果は未測定。速度の優位性は主張しない。

## 採用に必要な整理

A+ の PeakReport は 58 行、追加の公開型 10 個。A は 55 行、5 個。試作はランタイムを変更せず、補助型と暗黙変換、Prepare 拡張で実現した。製品化する場合は、既存 FieldSelection の内部に期待型を保持して検証を一本化し、追加配列や競合するオーバーロードを省く案を先に検討する。親子 ID 生成を本体と共通化し、別アセンブリでの利用も検証する。ネスト、Map、再帰を含む静的な全経路の型保証は未解決。通常の Inspect / Compare、動的定義、Reflection は引き続き独立して利用できる。

[CI 定義](../.github/workflows/typed-field-spike.yml) はコンパイル診断、出力照合、生成・実行コスト、MeasurementReport の Native AOT を別々に検査する。実行状態は [PR #286](https://github.com/P-tan/StructuralInspection/pull/286) を参照。

### Native AOT の確認

Linux x64 で MeasurementReport をそれぞれ別のビルド出力先へ発行した。通常生成は 3,239,472 B、A+ は 3,239,488 B。ネイティブ実行結果の標準出力は一致した。1 帳票、1 環境での値であり、別モデルのサイズ差は推定できない。試作の API 集計用リフレクションはこの発行に含めず、通常のマネージド実行で検証する。SDK の PublishAot をコマンドラインから一律指定すると、netstandard2.0 の生成器にも伝播して NETSDK1207 となった。試作では Trial.csproj 内でアプリだけに適用する。再現手順は上記 CI の native ジョブを参照。
