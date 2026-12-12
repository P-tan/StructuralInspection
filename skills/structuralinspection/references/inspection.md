# 比較対象・等価性・照合キーの設定

固定の契約はモデル上の属性を第一選択とする。実行時の条件、変更できない型、複合キーやカスタムComparerには InspectionConfiguration。生成経路と Reflection の双方で使用する。

## 比較用属性

| 属性 | 対象 | 意味と注意点 |
| --- | --- | --- |
| GenerateInspection | class / struct / interface | 宣言型に対する Inspect / CompareStructure 拡張を生成。ルートに付ける。到達する子型に一律に付ける必要はない。 |
| InspectionKey | 要素型の公開プロパティ・フィールド | 順序付き要素の直接メンバーを照合キーに指定。1メンバーのみ。複数属性では複合キーにならない。複合キーは KeyBy。キーは非null、一意、安定。 |
| InspectionId("stable.id") | 公開プロパティ・フィールド | メンバーの比較IDを明示。未指定はメンバー名。空白・重複不可。表示名やリソースキーとは独立。 |
| InspectionIgnore | プロパティ・フィールド | 既定の検査・比較から除外。取得済みSnapshotの後段Projectionでは復元できない。 |
| InspectionAtomic | class / struct / interface、プロパティ・フィールド | 値をScalarとして扱う。型の既定等価性（または明示Equality）が用途に合う場合だけ使う。 |
| InspectionStructural | class / struct / interface、プロパティ・フィールド | 対応する構造展開を明示。メンバー指定で型のAtomicを上書き可能。非対応型を対応可能にはしない。同一箇所のAtomicとの併用不可。 |

positional record のプロパティには `[property: ...]`。型属性は型宣言の直前。通常構造型の Atomic を Structural で解除できるが、既知の Scalar やコレクションを任意の Object へ変換する指定ではない。Ignore を Include で解除する際は対象のスキーマが対応している必要がある。

## 動的設定

`InspectionConfiguration.CreateBuilder()` で比較の対象・展開・等価性・キーを設定し Build。For<T>() / Member(x=>x.Property) / Elements<T>()。Key は直接メンバー、KeyBy は型付き計算キー（タプル等）。キーは安定、非null、一意。Comparer の等価性・ハッシュは整合させる。メンバー設定 > 型設定 > メンバー属性 > 型属性 > 既定。要素キーはコレクションメンバーの Elements 設定 > 要素型設定 > InspectionKey > 位置。InspectionIgnore は元データから除外する。非表示だけなら ProjectionIgnore を選ぶ。設定済みBuilderを変更しても Build 済みの設定は変化しない。型・メンバーの選択式は直接の宣言メンバーに限る（ネスト・算術式は KeyBy の計算式とは区別）。同一スコープ・軸の矛盾は拒否される。

| スコープ | 操作 |
| --- | --- |
| For<T>() | Atomic / Structural / Equality(comparer, policyId) / Key / KeyBy / Positional |
| For<T>().Member(selector) | Ignore / Include / Atomic / Structural / Equality / Elements<TElement>() |
| Member(selector).Elements<TElement>() | Key / KeyBy / Positional |

Key / KeyBy は任意の型付き Comparer と policyId を指定できる。KeyBy は計算済みキー（タプル等）を利用し、元メンバー由来の書式を自動推論しない。キーは非null・一意・安定、明示Comparerは等価性とハッシュが整合すること。InspectionConfiguration に Path 別設定はない。対応する Map / Set は実コレクションの有効キー比較ポリシーを保持し、順序付きシーケンスの既定は位置比較。空 Group も有効ポリシーを保持する。Flags は既定でビット集合として展開し、値全体を比較したい場合は Atomic。設定なしは null または InspectionConfiguration.Empty。比較ルールの変更は再 Inspect / CompareStructure が必要。

## 動的設定の実行例 A: 属性を持たない要素の複合キーと等価性

単独の Program.cs。InspectionConfiguration は比較時に渡す。文字列の大文字小文字を比較上無視する場合の設定と、表示のための書式変更は別物。複合キーには要素型の KeyBy を使う。

```csharp
using StructuralInspection;

var builder = InspectionConfiguration.CreateBuilder();
builder.For<Reading>().KeyBy(x => (x.Channel, x.Number));
builder.For<string>().Equality(StringComparer.OrdinalIgnoreCase);
var options = builder.Build();
var before = new Run([new(1, 1, "Peak", 10), new(2, 1, "Other", 20)]);
var after = new Run([new(2, 1, "OTHER", 20), new(1, 1, "PEAK", 11)]);
var changes = before.CompareStructure(after, options).Changes.ToArray();
var modified = changes.OfType<Change.Modified>().Single();
if (changes.Length != 2 || changes.OfType<Change.Reordered>().Count() != 1 ||
    modified.Path.LastSegment is not PathSegment.Member { Id: "Area" } ||
    modified.Before is not InspectionNode.Scalar { Value: 10d } ||
    modified.After is not InspectionNode.Scalar { Value: 11d })
    throw new InvalidOperationException("Composite key or equality contract failed.");

var oldTree = before.Inspect(options);
var newTree = after.Inspect(options);
if (!changes.SequenceEqual(oldTree.CompareStructure(newTree).Changes) ||
    !newTree.TryGetNode(modified.Path, out var found) ||
    found is not InspectionNode.Scalar { Value: 11d })
    throw new InvalidOperationException("Snapshot or path contract failed.");
foreach (var (path, scalar) in newTree.EnumerateScalars())
    Console.WriteLine($"{path.Count}: {scalar.Value}");

// 明示的 Reflection が必要な環境では宣言型を同じにする。
if (!changes.SequenceEqual(ReflectionInspection.CompareStructure<Run>(before, after, options).Changes))
    throw new InvalidOperationException("Reflection parity failed.");

[GenerateInspection]
public sealed record Run(IReadOnlyList<Reading> Readings);
public sealed record Reading(int Channel, int Number, string Label, double Area);
```

別のコレクションだけキーを変更する場合は `builder.For<Run>().Member(x => x.Readings).Elements<Reading>().KeyBy(x => (x.Channel,x.Number))`。位置比較へ戻すには同じ Elements スコープの Positional()。どちらも元の比較契約の変更なので同じ InspectionConfiguration で左右を Inspect/CompareStructure する。

