# モデル DLL のビルドと別アセンブリでの合成

[PR #286](https://github.com/P-tan/StructuralInspection/pull/286) の追加実験。測定対象は 61aff967964129b5cf29966660bbbab8d3fcc194。後続の b01588d は Trial の Native AOT 設定と文書だけを変更した。製品用の変更は含めない。

**結論**　A+ でコンパイルしたモデルの DLL を、生成器を導入しないアプリから選択・比較できた。複数のモデル DLL に補助型をそれぞれ埋め込む設計は採用できない。静的な選択を同じ Prepare に渡すには、共通の型に収束させる必要がある。

## ビルド時間

[全試行](results.txt)。Debian 13 x64、SDK 11.0.101、net10.0、Release、警告エラー扱い。1 クラスに 500 個の int プロパティを宣言。ランタイムと生成器を先にビルドし、参照先の再ビルドと restore は測定に含めない。アプリ側に補助型を含める。dotnet コマンドの起動から終了までを、1 周予熱後に開始順を回しながら 4 周計測した中央値。コンパイラサーバーは既定設定。共有環境での小規模な観測であり、IDE、巨大なソリューション、コールド起動には外挿しない。

| 条件 | Rebuild ms | 変更なし ms | 無関係なファイル変更 ms |
|---|---:|---:|---:|
| 生成器なし | 697 | 509 | 569 |
| 通常の生成 | 767 | 509 | 725 |
| A | 786 | 475 | 761 |
| A+ | 869 | 522 | 782 |

生成器なしは型宣言だけで、同等の機能を提供しない。変更なしは MSBuild の省略が効く。A+ と通常生成との差は、この試行で Rebuild が +102 ms、無関係な編集が +57 ms。生成処理だけを比較する場合は [Roslyn 測定](../Cost/README.md) を参照。

## 合成時の制約

[検証結果](compose.txt)。両方の DLL に独立して型付き列を生成し、計算 View として合成する。どちらも同じ int 列を持ち、別の CatalogId を持つ。

```csharp
var catalog = Reading.CreateFieldCatalog()
    .Extend(Offset.CreateFieldCatalog(), r => new Offset(r.Amount + 5));
var left = Reading.Fields.Amount.Select();
var right = Offset.Fields.Amount.Select();
var results = catalog.Prepare(left, right).Read(new Reading(10));
```

1. 各 DLL に同名の TypedSelection を定義すると、単独では使えても上記の Prepare で CS1503 が出る。片方を明示的に FieldSelection に戻すと 10 と 15 を取得できるが、その選択では型の再検証を失う。
2. 補助型を共通 DLL に集約すると上記のまま 10 と 15 を取得できる。対照実験ではスカラー用の生成コードからアクセスする 3 宣言だけを public にした。製品の公開面は未承認。繰り返しを含む DLL 間の合成は未検証。

## 再実行

この測定ブランチのルートから実行する。個別アプリの作業場所は一時ディレクトリに作る。

```bash
dotnet build eng/spikes/TypedFields/Trial.csproj -c Release -warnaserror --source https://api.nuget.org/v3/index.json
cd eng/spikes/TypedFields/Build
python3 -B measure.py
python3 -B compose.py
```
