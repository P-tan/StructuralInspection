# Reflection による属性不要の実装

モデルに GenerateInspection を付けられない、外側の生成ルートも定義しない、あるいは生成コードに依存しない利用を選ぶ場合は、明示的な ReflectionInspection を使う。ルート・子型に属性がないモデルにも適用できる。既存の対応属性があればその設定も利用される。比較・投影・表示の結果と Options は生成経路と共通。

- `ReflectionInspection.Inspect<T>(value, options)`：元ツリーを取得する。
- `Comparison.HasChanges` / `Comparison.Changes`：変更有無の短絡評価・差分の遅延列挙。
- `ReflectionInspection.CompareStructure<T>(before, after, options)`：左右の元ツリーと差分を保持する。

T は比較したい宣言型。同じ宣言型の左右を比較する。実行時型の自動展開を期待しない。options は省略可能。属性を付けられない場合は型付き Options で設定する。

## ピークの ID を指定して面積を比較する

`CreateFieldCatalog` にキー設定を渡すと、入力なしで `Repetition.KeyType` を確認できる。下の例では ID 1 のピークが 2 行目に移動する。指定した 1 行の面積だけを比較すると 12 から 13 への変更が 1 件、モデル全体では並び替えを含めて 2 件になる。

## 属性不要の Reflection 経路の実行例

既存型を変更せず、型付き Options でキーと比較対象を指定する。独立 Program.cs。生成属性・生成メソッド・手製の反射処理は不要。

```csharp
using StructuralInspection;

var builder = InspectionConfiguration.CreateBuilder();
builder.For<Method>().Member(x => x.Cache).Ignore();
builder.For<Peak>().Key(x => x.Id);
var options = builder.Build();

var before = new Method(10, [new Peak(1, 12), new Peak(2, 20)]);
var after = new Method(11, [new Peak(2, 20), new Peak(1, 13)]);
var catalog = ReflectionInspection.CreateFieldCatalog<Method>(new CatalogId("method"), options);
var peaks = new FieldReference(catalog.Id, new("auto:m:Peaks"));
var area = new FieldReference(catalog.Id, new("auto:m:Peaks/e/m:Area"));
if (!catalog.TryGetField(peaks, out var list) ||
    list.Repetition is not { Kind: GroupKind.KeyedSequence } repeat ||
    repeat.ElementType != typeof(Peak) || repeat.KeyType != typeof(int))
    throw new InvalidOperationException("Unexpected peak definition.");
var selected = catalog.Prepare(new FieldSelection(area, ElementSelector.ByKey(peaks, 1)));
if (selected.Read(before).Single() is not FieldValue.Present { Scalar.Value: 12d } ||
    selected.Read(after).Single() is not FieldValue.Present { Scalar.Value: 13d } ||
    selected.CompareStructure(before, after).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("Unexpected selected peak.");

var snapshot = ReflectionInspection.Inspect<Method>(after, options);
var changes = ReflectionInspection.CompareStructure<Method>(before, after, options).Changes.ToArray();
var comparison = ReflectionInspection.CompareStructure<Method>(before, after, options);
if (changes.Length != 2 ||
    changes.OfType<Change.Modified>().Count() != 1 ||
    changes.OfType<Change.Reordered>().Count() != 1 ||
    !changes.SequenceEqual(comparison.Changes) ||
    !snapshot.Equals(comparison.After))
    throw new InvalidOperationException("Reflection contract failed.");

public sealed record Method(int Cache, IReadOnlyList<Peak> Peaks);
public sealed record Peak(int Id, double Area);
```

Reflection は実行時に宣言型のメタデータと型付き実行計画を解決する。RequiresUnreferencedCode / RequiresDynamicCode があり、Native AOT・trimming は保証外。生成できる場合は生成経路を選ぶ。比較設定は [inspection.md](inspection.md)、結果の利用は [results.md](results.md)、投影と表示は [projection.md](projection.md) / [presentation.md](presentation.md) を参照。StructuralInspection.Generated の GeneratedSchema / GeneratedSchemaFactory / GeneratedMember および InspectionRuntime は生成コード用であり、利用側から直接構築・呼出ししない。
