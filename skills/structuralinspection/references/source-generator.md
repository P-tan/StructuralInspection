# Source Generator による宣言的実装

モデルまたは外側ルートに属性を付けられる場合の第一選択。対象ルートに `[GenerateInspection]` を付け、`using StructuralInspection;` で Inspect / Compare の拡張を利用する。Generator は NuGet に同梱される。到達する子型への属性の一律指定、共通インターフェース、partial 宣言は不要。Native AOT / trimming 対象では生成経路を使い、実際に publish/run で検証する。

固定の比較・投影・表示設定はモデルの属性で宣言し、属性で表現できない条件や用途別の上書きには対応する Options を使う。positional record は `[property: ...]`。生成対象型・メンバーが対応していない場合は診断に従う。SI001 を無視して暗黙に Reflection へ切り替えない。

## 生成経路の実行例

独立 Program.cs（implicit usings 有効）。ピークを ID で照合し、型付きの変更前後の値を得る。表示設定が不要なら Projection / Presentation を使う必要はない。

```csharp
using StructuralInspection;

var before = new Method([new Peak(7, 12.3), new Peak(8, 20)]);
var after = new Method([new Peak(7, 13.5), new Peak(8, 20)]);
var snapshot = after.Inspect();
var changes = before.Compare(after).Changes.ToArray();
var comparison = before.Compare(after);

if (changes.Single() is not Change.Modified
    {
        Before: InspectionNode.Scalar { Value: 12.3d },
        After: InspectionNode.Scalar { Value: 13.5d }
    } ||
    !snapshot.Equals(comparison.After) ||
    !changes.SequenceEqual(comparison.Changes))
    throw new InvalidOperationException("Unexpected comparison.");

[GenerateInspection]
public sealed record Method(IReadOnlyList<Peak> Peaks);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

共通の入力契約と API は [entrypoints.md](entrypoints.md)。比較設定は [inspection.md](inspection.md)、結果の利用は [results.md](results.md)、出力構造と書式は [projection.md](projection.md) / [presentation.md](presentation.md)、診断は [diagnostics.md](diagnostics.md)。
