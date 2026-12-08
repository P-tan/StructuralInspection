# StructuralInspection 利用ガイド

対象: .NET 10、v2.0.0。公開済みv1.0.0にはv2固有のAPIは含まれません。実装仕様の背景は [design.md](design.md)、動作例は [テスト](../tests/StructuralInspection.Tests/) を参照してください。

## 目次

1. [導入](#1-導入)
2. [最小の実行例](#2-最小の実行例)
3. [対象となるデータ型と属性](#3-対象となるデータ型と属性)
4. [Inspect：レポート・設定一覧](#4-inspectレポート設定一覧)
5. [Diff：詳細な変更追跡](#5-diff詳細な変更追跡)
6. [コレクションの比較](#6-コレクションの比較)
7. [多言語リソース](#7-多言語リソース)
8. [診断とトラブルシューティング](#8-診断とトラブルシューティング)
9. [APIリファレンス](#9-apiリファレンス)
10. [設計上の契約・性能・監査](#10-設計上の契約性能監査)
11. [開発・検証・リリース](#11-開発検証リリース)

## 1. 導入

ランタイムは net10.0、Generator は Roslyn ホスト互換性のため netstandard2.0 です。利用側には .NET 10 SDK と C# 対応コンパイラが必要です。ライブラリは UI、CFAA に依存しません。結果モデルは ValueCollections に依存します。プライベートフィードの設定は [NuGet設定](nuget.md) を参照してください。NuGet パッケージには Generator DLL が analyzer として同梱されます。Generator の NuGet を別に追加する必要はありません。

### Private Release から使用する

[Releases](https://github.com/P-tan/StructuralInspection/releases) で、利用できるリリースの .nupkg をダウンロードし、例えば ./packages に置きます。以下は利用可能なリリースバージョンを指定する例です。NuGet.org には公開していません。

```bash
dotnet new console -f net10.0 -o Demo
dotnet add Demo/Demo.csproj package StructuralInspection --version 2.0.0 --source ./packages
dotnet run --project Demo
```

継続開発では社内 NuGet フィードやローカルフィードを NuGet.Config に登録し、通常の PackageReference として利用します。

```xml
<ItemGroup>
  <PackageReference Include="StructuralInspection" Version="2.0.0" />
</ItemGroup>
```

### ソースから利用する

リポジトリをクローンしてプロジェクト参照する場合は、利用側プロジェクトにランタイムと analyzer の両方を設定します。以下の相対パスは配置に合わせて変更してください。

```xml
<ItemGroup>
  <ProjectReference Include="../StructuralInspection/src/StructuralInspection/StructuralInspection.csproj" />
  <ProjectReference Include="../StructuralInspection/src/StructuralInspection.Generator/StructuralInspection.Generator.csproj"
                    OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
</ItemGroup>
```

## 2. 最小の実行例

以下をコンソールアプリの Program.cs に配置します。トップレベルステートメントは型宣言より前に置きます。

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using StructuralInspection;

var before = new Document(
    new Parameters(0.01, 7),
    new[] { new Peak(1, 120), new Peak(2, 200) });
var after = before with
{
    Parameters = before.Parameters with { Threshold = 0.05 },
    Peaks = new[] { new Peak(1, 135), new Peak(3, 300) }
};

ValueTree tree = after.Inspect();
var changes = before.Diff(after);

foreach (var change in changes)
{
    var path = string.Join("/", change.Path.RootFirst().Select(s => s switch
    {
        Member m => m.GetDisplayName(),
        Element e => $"[{e.Key}]",
        StructuralInspection.Index i => $"[{i.Position}]",
        _ => throw new NotSupportedException()
    }));
    Console.WriteLine($"{change.Kind}: {path}");
}

[GenerateInspection]
public sealed record Document(Parameters Parameters, IReadOnlyList<Peak> Peaks);
public sealed record Parameters(double Threshold, int Window);
public sealed record Peak([property: InspectionKey] int Id, double Area);
```

検出結果は4件です。Threshold の変更、ID=2 の削除、ID=1 の Area の変更、ID=3 の追加です。Window の変更はありません。順序付き ID コレクションで surviving keys の相対順が同じなので Reordered は発生しません。

Inspect と Diff はビルド時に拡張メソッドとして生成されます。型に partial や共通インターフェースを要求しません。呼び出し元では using StructuralInspection; が必要です。

## 3. 対象となるデータ型と属性

| 型 | 構造解釈 |
| --- | --- |
| class・struct・interface（recordを含む） | 宣言型のpublicインスタンスフィールド・読み取り可能な非indexerプロパティを再帰走査 |
| 既知の数値型・bool・char・string・通常のenum・日時・Guid | Scalarとして扱う |
| [Flags] enum | 有効ビットごとの Group(Set)。InspectionAtomic で Scalar に変更可能 |
| nullable | null は Scalar(null)。存在する値は型に応じて処理 |
| IReadOnlyDictionary<TKey,TValue> | Map / OrderedMap、キーによる対応 |
| IValueMultiMap<TKey,TValue> | Map of Set、キーと内部集合による対応 |
| IValuePriorityQueue<TElement,TPriority> | Sequence、dequeue順の位置比較 |
| IReadOnlySet<T> | Set、要素の値による対応 |
| IReadOnlyList<T> / IReadOnlyCollection<T> | Sequence / KeyedSequence、列挙順またはInspectionKeyによる対応 |
| 表現不能型・曖昧な継承・非対応コレクション | SI001。表現可能な型は明示Atomicで扱える場合がある |

ルートはアクセス可能な非ジェネリック型を基本とします。ネスト型には GenerateInspection は不要ですが、ネスト型単体に対する拡張メソッドを生成する場合はルートとして指定します。任意のインターフェース実装や派生型の実行時探索は行いません。

| 属性 | 対象 | 意味 |
| --- | --- | --- |
| GenerateInspection | 型 | Inspect/Diff 拡張メソッドの生成 |
| InspectionKey | 要素型のプロパティ・フィールド | キーによる要素照合（属性では1つのみ） |
| InspectionIgnore | プロパティ・フィールド | 投影から除外。キー照合は独立 |
| InspectionAtomic | 型・プロパティ・フィールド | 展開せず一つの値として扱う |
| InspectionStructural | 型・プロパティ・フィールド | 対応する通常構造型の明示展開 |
| InspectionId("id") | プロパティ・フィールド | Member.Id を明示 |
| Display(Name=..., ResourceType=...) | プロパティ・enum フィールド | 表示名の設定 |
| InspectionFormatter(typeof(...), Target=...) | プロパティ | 型付きの表示Formatter |
| DisplayFormat | Scalarプロパティ | 標準の複合書式とnull表示 |

```csharp
[GenerateInspection]
public sealed record Measurement(
    [property: InspectionId("measurement.name")] string Name,
    [property: InspectionIgnore] string Secret,
    [property: InspectionAtomic] DataReference RawData);
public sealed record DataReference(string ContentId, long Length);
```

位置指定 record では必ず property: を使用します。InspectionAtomic はハッシュ化・コピー・要約を自動で行うものではありません。EqualityComparer<T>.Default の比較と元の値の保持を行います。巨大配列や参照等価性の型には、値等価性を持つ小さな記述子を用意する方が適切です。InspectionIgnoreはInspect・Diffの投影から除外しますが、Identity用のキーGetterは実行される場合があります。機密保持を保証するものではありません。

### 動的Optionsと明示Reflection（v2 alpha）

```csharp
var builder = InspectionOptions.CreateBuilder();
builder.For<Peak>().Member(x => x.Area).Ignore();
var options = builder.Build();
var configured = before.Diff(after, options);
var reflected = ReflectionInspection.Diff(before, after, options);
```

Buildで作成したOptionsは不変です。生成経路ではReflectionへ暗黙にフォールバックしません。ReflectionはGenerateInspection属性を必要としませんが、Native AOT・trimmingは保証対象外です。Includeは対応する除外メンバーを復元できます。非対応の生成Descriptorは明示的に拒否します。For<T>().Key(x => x.Id)や2成分のKeyでSequenceのIdentityを指定でき、コレクション単位のElements<T>().Positional()で位置比較に切り替えられます。詳細な対応境界は[現行設計仕様](design.md)を参照してください。

## 4. Inspect：レポート・設定一覧

Inspect は値を翻訳済みの文字列に変換せず、型付きの値と名前のツリーを返します。

```text
Group(Object)
  Member(Parameters) -> Group(Object)
    Member(Threshold) -> Scalar(0.05)
    Member(Window) -> Scalar(7)
  Member(Peaks) -> Group(KeyedSequence)
    Element(1) -> Group(Object)
      Member(Id) -> Scalar(1)
      Member(Area) -> Scalar(135)
    Element(3) -> ...
```

Member.Id の既定値はローカルのメンバー名です。表示時に Member.GetDisplayName() を使います。

次はツリーをレポート用のインデント付き文字列にする例です。利用アプリ側に置く純粋な変換処理であり、StructuralInspection の組み込み renderer ではありません。

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using StructuralInspection;

static string Label(PathSegment name, CultureInfo culture) =>
    name is Member ? name.GetDisplayName(culture) : $"[{name.GetDisplayName(culture)}]";

static IEnumerable<string> Render(ValueTree tree, CultureInfo culture, int depth = 0)
{
    string indent = new(' ', depth * 2);
    switch (tree)
    {
        case Scalar scalar:
            yield return indent + scalar.GetDisplayValue(culture);
            break;
        case Group group:
            foreach (var child in group.Children)
            {
                if (child.Value is Scalar s)
                    yield return $"{indent}{Label(child.Name, culture)}: {s.GetDisplayValue(culture)}";
                else
                {
                    yield return $"{indent}{Label(child.Name, culture)}:";
                    foreach (var line in Render(child.Value, culture, depth + 1))
                        yield return line;
                }
            }
            break;
    }
}
```

呼び出し例: string.Join(Environment.NewLine, Render(document.Inspect(), CultureInfo.CurrentCulture))。

UI の TreeView、表、PDF、HTML 等への変換にも同じツリーを使用できます。単位、有効数字、行順の指定、HTML エスケープ、レポートのレイアウトはアプリ側の責務です。空 Group は存在する空コレクションであり、Scalar(null) と異なります。

## 5. Diff：詳細な変更追跡

before.Diff(after) は IEnumerable<Change> を返します。空であれば **走査対象の比較規則上** 差分なしです。Any() で変更の有無を早期判定し、ToImmutableArray() で全差分を確定できます（using System.Collections.Immutable が必要）。列挙ごとに再計算し、例外も列挙時に発生します。部分列挙は未走査部分の入力検証を保証しません。InspectionIgnore があるため、すべてのデータが等しいことを意味するわけではありません。

| ChangeKind | Before | After | 内容 |
| --- | --- | --- | --- |
| Added | null | ValueTree | 要素が追加された |
| Removed | ValueTree | null | 要素が削除された |
| Modified | ValueTree | ValueTree | 値または null 状態が変わった |
| Reordered | — | — | BeforeOrder / AfterOrder に共通キーの相対順を保持 |

Before/After の null はノードの不在を意味し、Scalar(null) は存在する null 値です。追加・削除時は要素の部分ツリーを保持します。Nullable や参照型が null から非 null に変わる場合は、既存メンバーの Modified です。

Path は ValueStack<PathSegment> で leaf-first（Peek が末端）です。ルートからの表示は RootFirst() を使います。Object の Diff は Member.Id の ordinal 順で走査し、Inspect の表示順とは独立です。Root 自体の差分では空 Path になる場合があります。

### 表示パス・レポートの階層省略

構造上のグループを残しながら、表示上だけ親メンバーを省略する場合は、属性 `[Display(Name = "")]`（recordの位置指定メンバーなら `[property: Display(Name = "")]`）、または次のOptionsを利用できます。

```csharp
builder.For<Document>().Member(x => x.Parameters).DisplayName("");
```

例えばDiffの表示パスでは、空のメンバー表示名だけを除外します。キー・indexは空の表示名でも意図的に除外しません。

```csharp
var context = PresentationContext.Current;
var path = string.Join("/", change.Path.RootFirst()
    .Select(segment => (Segment: segment, Label: segment.GetDisplayName(context)))
    .Where(x => x.Segment is not Member || x.Label.Length != 0)
    .Select(x => x.Label));
```

Inspectのレポートも同様に、表示名が空で値がGroupの場合は、見出しを描画せず現在の表示深度でその子を描画します。Scalarの空ラベルをどう表示するかは利用側で決定してください。nullの表示名は元の名前へのフォールバックを意味し、省略ではありません。

この方法は表示のみを変更し、Group、Member.Id、Change.Path、等価性、ハッシュ、差分の意味論を維持します。表示名の一致は許容されるため、Flatten後に同名の葉が存在する場合があります。表示パスを一意な識別子や監査記録に使用せず、元の型付きPathを保持してください。構造そのものを平坦化する機能とは区別します。

```csharp
foreach (var change in before.Diff(after))
{
    var leaf = change.Path.IsEmpty ? null : change.Path.Peek();
    var rootFirst = change.Path.RootFirst();
    // change.Before / change.After を UI の ValueTree 表示に渡す。
}
```

Path は path.Equals(otherPath) で値等価性を比較できます。Group.Children は ValueArray で、Group 自体は Object/Map/Set の順序を無視して比較します。Sequence/KeyedSequence は順序付きです。Change や ValueTree 全体の値等価性は record の Equals で利用できます。

差分は変更表示用データであり、汎用パッチや完全な操作履歴ではありません。Undo/Redo は元の Snapshot を管理してください。

## 6. コレクションの比較

Generator は宣言型の読み取り専用インターフェースから方式を決めます。具体的な List、対応する Dictionary、HashSet、Immutable Collections および ValueCollections を利用できます。未知の辞書・集合の比較ポリシーは拒否します。単なる IEnumerable<T> を一般に走査する機能はありません。

### 6.1 IDなしリスト・コレクション

```csharp
[GenerateInspection]
public sealed record Signal(IReadOnlyList<double> Values);
```

[10,20] → [10,25,30] は index=1 の Modified と index=2 の Added。途中への挿入で位置がずれた場合も位置比較になるため、後続要素の Modified が発生し得ます。編集距離や最長共通部分列による要素対応は行いません。

### 6.2 ID付きリスト

```csharp
public sealed record Component([property: InspectionKey] Guid Id, string Name);

[GenerateInspection]
public sealed record Method(IReadOnlyList<Component> Components);
```

| Before | After | 結果 |
| --- | --- | --- |
| A, B | A, B(値変更) | B の変更メンバーだけ Modified |
| A, B | X, A, B | X の Added、Reordered なし |
| A, B, C | B, A, C | Reordered |
| A, B | A, C | B Removed、C Added |

InspectionKey は non-null・一意・安定であること。ID変更は Removed + Added として扱われます。複数の InspectionKey は SI001。複合キーが必要なら、等価性が定義された一つのキー型に集約します。

BeforeIndex/AfterIndex は ordered collection の Removed/Added に付与されるゼロ始まりの位置です。Modified に必ず付与されるわけではありません。Reordered の BeforeOrder/AfterOrder は ValueArray<Element> で共通キーの順序を保持します。各要素の移動操作や完全な前後リストを表すものではありません。

### 6.3 辞書・集合

```csharp
[GenerateInspection]
public sealed record Settings(
    IReadOnlyDictionary<string, double> Limits,
    IReadOnlySet<string> EnabledFeatures);
```

辞書はキーに対応する値の追加・削除・再帰的変更を検出します。集合は値をキーとして扱い、主に追加・削除を検出します。通常の辞書・集合は順序非依存で、OrderedDictionary は順序変更も検出します。列挙順に依存した出力順序を永続フォーマットとして利用しないでください。

対応する辞書・集合は固有のComparerでキーを照合します。既知の標準Comparerはポリシー識別子、それ以外は参照同一性で区別し、実効ポリシーの変更はコレクション全体のModifiedです。ネイティブの値ComparerはScalarの既定設定にのみ適用し、構造値を暗黙にAtomic化しません。集合のComparerは照合に使用し、展開された値の等価性とは独立です。未知のポリシーはNotSupportedExceptionです。詳細は[設計仕様](design.md)を参照してください。Map と明示的なキー付きSequenceのnullキー・重複キーは Inspect または差分走査で ArgumentException。Setでは宣言型が許容するnull要素を保持します。Element.CreateSetElement<T> でnullを含む型付き集合識別子を構築できます。ネイティブ集合のComparerがnullと非nullを同じキーと見なす場合にも、Scalarの値等価性は独立して判定します。キー付きリストの null 要素は非対応です。同一参照で短絡した Diff は入力の妥当性検証を行いません。

### 6.4 等価性ドメインとComparer

ValueCollections の等価性ポリシー、および既知の BCL Dictionary/HashSet/Immutable/Frozen の Comparer を使用します。キー照合と Element の等価性・ハッシュは同じ comparer identity に従います。OrderedDictionary は KeyedSequence として順序を比較します。ネイティブ値ComparerはScalarに適用し、構造値はメンバーを比較します。例えば大文字小文字を無視する集合で abc と ABC は同じキーとして照合されますが、既定の値等価性では Modified になります。Map のキーの表記だけの変更は差分になりません。実効ポリシー・ordered/unordered の違いはコレクション全体の Modified となります（空でも区別）。任意の comparer の同値性は推定しません。

順序とハッシュ等価性の両方を明示できない BCL sorted collection は、非 string の既定順序（整合性は利用者の契約）または ordinal/ordinal-ignore-case string 順序のみ対応します。それ以外の未知の map/set は NotSupportedException です。ValueCollections の対応する型を利用するか InspectionAtomic を明示してください。InspectionKey と非 default sequence comparer の併用も拒否します。PriorityQueue は IValuePriorityQueue として宣言すると、dequeue 順の位置ベースの構造差分 (GroupKind.Sequence) を生成します。各要素は Element と Priority のペアです。重複と FIFO tie を保持し、順序ComparerおよびScalarに適用される実効値Comparerの変更はコレクション全体の Modified とします。InspectionFormatter の Element は要素、Key は優先度に適用します。PriorityQueueを一般のIReadOnlyCollectionに型消去した場合は明示的に拒否します。MultiMap は IValueMultiMap として宣言された場合に対応し、一般の IReadOnlyDictionary に型消去された場合には未知のポリシーとして拒否します。

Stack、Queue、Deque、List、Arrayは列挙順のSequenceとして正規化します。キー付きSequenceおよびOrderedMapはKeyedSequenceです。Map、Set、Objectの順序は非意味的です。異なるドメインへの変更はコレクション全体のModifiedとして返ります。Change.PolicyChangesはDomain、KeyEquality、ValueEquality、Orderingを区別し、GroupのCustomKeyComparer、CustomValueComparer、OrderingComparerで元のComparerの参照を取得できます。Group.KeyTypeは空のキー付きグループでも宣言型を保持します。標準ポリシーの識別とプロセス内の参照同一性は永続化用識別子ではありません。

## 7. 多言語リソース

Member.Id と表示名は別の情報です。Member.Id は構造的識別子で、既定値はローカルのメンバー名です。OriginalName と DeclaringType は識別子から独立したメタデータです。型やメンバーを改名しても識別子を維持したい場合は InspectionId を明示します。表示名や現在の文化は Member の等価性・ハッシュに影響しません。

### 7.1 固定ラベル

```csharp
using System.ComponentModel.DataAnnotations;
using StructuralInspection;

[GenerateInspection]
public sealed record Parameters(
    [property: Display(Name = "Detection threshold")]
    double Threshold);
```

### 7.2 .resx を使う

利用プロジェクトに Resources/Labels.resx（中立）と Resources/Labels.ja.resx を作成します。中立でキー Threshold を定義し、日本語に翻訳する場合のみ日本語ファイルにも定義します。中立値は Detection threshold、日本語値は 検出閾値。Visual Studio のリソースエディタを利用するか、通常の .resx 形式で作成します。

対応する strongly typed resource class を生成し、対象プロパティを public static string にします（Visual Studio の PublicResXFileCodeGenerator 等）。既存の自動生成クラスが internal getter の場合は公開設定を見直してください。自動生成に依存しない例として、Demo が既定のルート名前空間で、Resources/Labels.resx が通常の EmbeddedResource の場合は次のアクセサも使用できます。

```csharp
using System.Globalization;
using System.Resources;

namespace Demo.Resources;

public static class Labels
{
    private static readonly ResourceManager Manager =
        new("Demo.Resources.Labels", typeof(Labels).Assembly);
    public static string Threshold =>
        Manager.GetString(nameof(Threshold), CultureInfo.CurrentUICulture)!;
}
```

ResourceManager の baseName は実際のマニフェストリソース名に合わせてください。モデル側:

```csharp
using System.ComponentModel.DataAnnotations;
using Demo.Resources;
using StructuralInspection;

[GenerateInspection]
public sealed record Parameters(
    [property: InspectionId("analysis.threshold")]
    [property: Display(Name = nameof(Labels.Threshold), ResourceType = typeof(Labels))]
    double Threshold);
```

表示時に次のように解決します。Inspect/Diff 時点では翻訳を確定しません。

```csharp
using System.Globalization;

var member = (Member)((Group)new Parameters(0.05).Inspect()).Children[0].Name;
var previous = CultureInfo.CurrentUICulture;
try
{
    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
    Console.WriteLine(member.GetDisplayName()); // Detection threshold
    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
    Console.WriteLine(member.GetDisplayName()); // 検出閾値
}
finally
{
    CultureInfo.CurrentUICulture = previous;
}
```

実アプリではアプリの言語設定に従います。既存のリソースアクセサが独自の Culture を設定している場合はその規則に従います。明示名も既定リソース設定もない場合、または取得したラベルが null の場合は Member.OriginalName にフォールバックします。アクセサが例外を送出した場合は呼び出し元に伝播します。Name 以外の Description/GroupName/Order 等は未対応です。

### 7.3 CultureInfo の明示指定と enum の翻訳

```csharp
public enum Mode
{
    [Display(Name = nameof(Labels.Enabled), ResourceType = typeof(Labels))]
    Enabled,
    [Display(Name = "Disabled")]
    Disabled
}

[GenerateInspection]
public sealed record Settings(Mode Mode);
```

Labels に Enabled の public static string プロパティと各 .resx のキーを追加します。表示時にカルチャを指定できます。

```csharp
var tree = (Group)new Settings(Mode.Enabled).Inspect();
var culture = CultureInfo.GetCultureInfo("ja-JP");
var name = tree.Children[0].Name.GetDisplayName(culture);
var value = ((Scalar)tree.Children[0].Value).GetDisplayValue(culture);
```

enum の元の値は Scalar.Value に保持します。辞書キー・集合の値・InspectionKey が enum の場合は Element.GetDisplayName(culture) も同じ翻訳を使用し、Diff のパスと Reordered の値にも対応します。通常の enum の未定義値は Enum.ToString() にフォールバックし、別名は最初に Display が付いた宣言を使用します。Flags enum は次節の規則を使用します。

明示指定では、リソース型のアクセス可能な static ResourceManager プロパティ、または型名に対応する通常の埋め込みリソースを使用します。非標準の埋め込み名の場合は ResourceManager を公開してください。スレッドの CurrentUICulture は変更しません。引数なしのMember.GetDisplayName()はアクセサの規則に従います。非 resx の独自アクセサは明示指定の対象外です。

### 7.4 Flags enum

```csharp
[Flags]
public enum Permission
{
    None = 0,
    [Display(Name = "Read")] Read = 1,
    [Display(Name = "Write")] Write = 2,
    ReadWrite = Read | Write
}

[GenerateInspection]
public sealed record Access(Permission Permissions,
    [property: InspectionAtomic] Permission AtomicPermissions);
```

Permissions は Group(Set) に展開されます。ReadWrite は Read と Write の2要素です。ゼロは空集合、nullable の null は Scalar(null) です。未定義ビットも型付きの Element と Scalar として保持し、符号付き基底型のビット幅を超えて展開しません。差分はビット単位の Added / Removed になります。

AtomicPermissions は元の enum 値を Scalar.Value に保持します。GetDisplayValue(culture) は個別ビットの表示名をカルチャのリスト区切りで連結します。ゼロの場合はゼロ値の表示名を使います。複合定数の表示名は使わず、個別ビットの表示と一致させます。辞書や集合のキーが Flags enum の場合、キー自体の同一性は複合値全体のままです。

Flags enum 全体をScalarとして扱うプロパティには InspectionAtomic を指定してください。

### 7.5 既定リソース型とコンパイル時検証

多言語表示を標準とするモデルでは、宣言アセンブリまたは宣言型に既定リソース型を設定できます。

```csharp
[assembly: InspectionResource(typeof(Labels))]

[GenerateInspection]
[InspectionResource(typeof(Labels), KeyPattern = "{Type}_{Member}")]
public sealed record Peak(
    double Area,
    [property: InspectionResourceKey(nameof(Labels.Threshold))] double Height,
    [property: Display(Name = "S/N")] double SignalToNoise);
```

既定パターンは `{Type}_{Member}`（Peak_Area）。固定トークンは `{Type}`（外側からのネスト型名を_で連結、ジェネリック引数なし）、`{Member}`（宣言名）、`{Namespace}`（ドットを_に変換、グローバル名前空間は空）。型の設定はアセンブリ設定を一組として上書きします。継承メンバーは実際の宣言型・宣言アセンブリに従い、InspectionIdとは独立します。enumフィールドにも適用します。個別キーのResourceTypeも指定可能です。明示Display.Name（ResourceTypeなしはリテラル）とInspectionResourceKeyは競合できません。Optionsの表示名、メンバー明示、宣言型既定、宣言アセンブリ既定、元のメンバー名の順です。既定がある場合、リソースプロパティ不足を元の名前で隠しません。同一リソース型内で異なる宣言メンバーの自動キーが衝突する場合、Generatorで検出可能な範囲でSI002となります。明示キーによる共用は可能です。

Generatorは、別アセンブリのリソース型も含め、アクセス可能なpublic static string getterを必須検証します。明示カルチャはResourceManagerを利用し、非標準埋め込み名にはアクセス可能なResourceManagerを公開してください。ニュートラルresxの追加検証が必要な場合のみ、EmbeddedResourceを保持したままAdditionalFilesに登録します。

```xml
<ItemGroup>
  <AdditionalFiles Include="Resources/Labels.resx" />
</ItemGroup>
```

同一アセンブリのリソース型の単純名と同名のニュートラルファイルを登録した場合に限り、キー不足・不正XML・複数候補をSI003で報告します。登録なし、翻訳ファイルのみの登録、外部アセンブリは型情報で検証し、SI004は発生しません。ファイル名の対応は規約であり、実際の埋め込み名やアクセサの実装まで保証しません。翻訳キー欠落は親カルチャ・ニュートラルへの正常なフォールバックとして許容します。翻訳の完全性と必要言語の定義はリソース提供側の責務です。

### 7.6 Scalarの書式設定

浮動小数点は R、日時は O、TimeSpan は c で精度を保持する標準表示を使用します。元の値・比較・ハッシュは変更しません。

```csharp
[GenerateInspection]
public sealed record Peak(
    [property: DisplayFormat(DataFormatString = "{0:R} min")] double Time,
    [property: InspectionFormatter(typeof(ConcentrationFormatter))] double Concentration);
public sealed class ConcentrationFormatter : IInspectionFormatter<double>
{
    public static string Format(double value, CultureInfo culture)
        => value.ToString("R", culture) + " mg/L";
}
```

DisplayFormat は Scalar プロパティ専用で DataFormatString / NullDisplayText を扱います。他の UI 用プロパティは適用しません。InspectionFormatter の Target は Value (既定)、Element (直接の collection 要素・map value)、Key (map/set/InspectionKey のキー)。グループ全体を文字列化したい場合は InspectionAtomic を明示してください。同一対象で属性が競合する場合、対象型が不適合の場合は SI005 でエラーにします。フォーマッターが null を返した場合は標準表示へフォールバックします。比較対象の型や値を変更しません。

Scalar.GetDefaultDisplayValue(culture) はカスタム書式を迂回します (enum の標準翻訳は保持)。Change.GetScalarDisplay(context) は異なる Scalar 同士の Modified に対し、指定された表示を保持し、HasDisplayCollision で文字列の一致を通知します。衝突時に自動で標準表示へ切り替えません。他の Change は null を返します。PresentationContext は数値・日時書式の Culture とリソース翻訳の UICulture を分離します。引数なしの場合は表示時点の両カルチャを取得します。標準表示が衝突する任意型・enum は自動で一意文字列化できません。Key の表示はパス識別子の等価性には影響しません。

## 8. 診断とトラブルシューティング

Generator診断（SI001、SI002、SI003、SI005）は、エラーの対象、期待する条件、実際に検出した問題、修正案を英語の1行メッセージで提示します。リソース診断では完全修飾メンバー名・完全修飾リソース型とアセンブリ・解決キー・設定の由来（型/アセンブリ/個別指定）・自動キーのKeyPatternを表示します。SI003では登録済みニュートラルresxのパスを表示します。SI002のアクセサ欠落と型・アクセス修飾子の不正を区別します。未登録resxの位置や内容を推測しません。診断IDとseverityを維持し、文章全体の固定文字列は契約としません。

| 診断 | 重大度 | 原因と対処 |
| --- | --- | --- |
| SI001 | Error | 非対応型、複数の属性キー、重複/空 Member ID、不適切なルート。型・属性を修正 |
| SI002 | Error | 無効なリソース型・キー・アクセサ・命名規則・競合 |
| SI003 | Error | 登録された同名ニュートラルresxのキー不足、不正XML、複数候補 |
| SI005 | Error | Formatterの対象型・スコープ・書式の不整合。属性設定を修正 |

- Inspect/Diff が見つからない: using StructuralInspection、GenerateInspection、.NET 10 SDK、analyzer 同梱/参照、Generator 診断を確認。
- 日本語に切り替わらない: CurrentUICulture とアクセサ、satellite assembly、ResourceManager baseName を確認。
- 差分が出ない: 同一インスタンスを破壊的変更していないか、InspectionIgnore/Atomic、値等価性を確認。
- 追加/削除のつもりが Modified: IDのないコレクションは位置比較。安定 ID を指定。
- 例外: null/重複キー、循環参照、不正な getter、default ImmutableArray を確認。循環・深度超過はガード付き経路で拒否します。
- Index が曖昧: System.Index と区別するため StructuralInspection.Index と指定。

## 9. APIリファレンス

公開型の定義は [Model.cs](../src/StructuralInspection/Model.cs) が正本です。手動構築では宣言型を保持する `Scalar.Create<T>`、`Element.Create<TKey>`、`Element.CreateSetElement<T>` を推奨します。型なしコンストラクターの結果は型付きノードと等価とは限りません。[移行ガイド](v2-migration.md)も参照してください。

| API | 戻り値・意味 |
| --- | --- |
| generated Inspect(this T value) | ValueTree |
| generated Diff(this T before, T after) | IEnumerable<Change> |
| Member(string Id) | 言語非依存のメンバー識別子 |
| Member(string id, Func<string?> displayName) | 表示名アクセサ付きの Member |
| Member.GetDisplayName() | アクセサのカルチャで表示名を解決 |
| PathSegment.GetDisplayName(CultureInfo) | メンバー・要素・位置の表示名を指定カルチャで解決 |
| Scalar.GetDisplayValue(CultureInfo) | enum の翻訳、通常値の書式化 |
| Element(object Key) | 要素の ID/辞書キー/集合の値 |
| Index(int Position) | ゼロ始まりの位置 |
| Scalar(object? Value) | 単一値 |
| Group(GroupKind kind, ValueArray<NamedValue> children) | 子ノードを持つ構造 |
| NamedValue(PathSegment Name, ValueTree Value) | 子ノードと識別子 |
| Added(path, after, afterIndex?) / Removed(path, before, beforeIndex?) | 追加・削除 |
| Modified(path, before, after) | 変更 |
| Reordered(path, beforeOrder, afterOrder) | 共通キーの相対順序変更 |
| InspectionPath.RootFirst(path) | ValueArray<PathSegment> |

GroupKind: Object / Sequence / KeyedSequence / Map / Set。ChangeKind: Added / Removed / Modified / Reordered。InspectionRuntime は生成コード用の実装補助であり、通常の利用側から直接呼ぶことは想定していません。生成拡張メソッドを持つクラスは internal のため、別アセンブリに公開する場合はアプリ自身が必要なラッパーを提供します。

## 10. 設計上の契約・性能・監査

- ReadOnly は Immutable の保証ではありません。入力は独立した安定 Snapshot とし、走査中も内容を変更しないでください。getter は副作用なし、データ構造は非循環を前提とします。
- Inspect は全対象を展開。Diff は遅延列挙で元データを直接比較し、同じ参照を短絡します。深い値等価性の事前走査は行いません。変更されていないコレクションの内部ノード共有の最適化は未実装です。
- パスへの Push は O(1)。ただし走査するメンバーごとにパス等を生成する場合があり、差分がないときのアロケーションがゼロになるわけではありません。
- 位置比較は列挙ベースで概ね O(n+m)、キー比較は標準ハッシュテーブルを用いた期待 O(n+m)（値の再帰比較、キー比較コストを除く）。キー付き比較は O(n+m) の補助記憶を使用。計測結果は[ベンチマーク](../benchmarks/DiffBenchmarks/README.md)を参照してください。
- Scalar と Element は元の値・キーを保持します。可変値を複製したり、シークレットを自動で削除したりしません。InspectionIgnore を使って明示的に除外してください。
- 監査では Member.Id を保存し、必要な型識別・値の正規化・スキーマ版・操作主体・時刻・OperationId 等をアプリ側で付加してください。GetDisplayName や delegate を永続フォーマットに含めないでください。汎用シリアライズ、パッチ適用、履歴管理、監査完全性は提供しません。
- Diff は最終 Snapshot の差であり途中の変更を復元しません。監査・Undo/Redo・未保存判定は独立した責務です。
- 任意のポリモーフィズム、循環グラフ、未知のComparerポリシー、リストの編集距離、必須言語一覧の自動検証、汎用 UI/レポート出力を提供しません。

## 11. 開発・検証・リリース

```bash
python3 eng/validate.py
dotnet restore StructuralInspection.slnx -warnaserror
dotnet build StructuralInspection.slnx -c Release --no-restore -warnaserror
dotnet test StructuralInspection.slnx -c Release --no-build
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-build -o artifacts -warnaserror
```

生成ファイルを確認したい場合は利用プロジェクトのビルドで EmitCompilerGeneratedFiles=true を指定します。通常は obj 以下に出力されます。

```bash
dotnet build -p:EmitCompilerGeneratedFiles=true
```

[CI](https://github.com/P-tan/StructuralInspection/actions) ではビルド、xUnit、パッケージング、独立コンシューマーによる同梱 Generator の動作検証を実行します。main への push で検証成功後、該当バージョンの private GitHub Release を作る構成です。既存リリースのアセットは上書きしません。最新の公開可否・検証結果は Actions と Releases で確認してください。

## 手動で結果モデルを構築する場合

Scalar・Element・Member・Index・NamedValue・Changeの値や識別子は構築時に確定します。`with`で値やキーだけを書き換えることはできません。新しい値は新しいノードとして構築します。Groupは子の識別子の重複、nullの子、既定以外の子要素Comparer、およびキー型・識別ポリシーの混在を拒否します。キー付きGroupは Group.CreateKeyed<TKey>(kind, children, comparer, policyId) で空の場合も宣言型とポリシーを指定できます。非空の手動Groupは型付きElementから推定します。Changeは4種類のsealed recordで、各型が必要なペイロードのみを保持します。Reorderedは重複のない同じ識別子集合の異なる順序を要求し、Pathには既定のPathSegment Comparerを使用します。Scalar(null)はnull値の存在を表します。Change.Before/Afterとインデックスは読み取り専用の利便性APIであり、ReorderedではBeforeOrder/AfterOrderを参照します。

スキーマは有限の型グラフとし、生成する異なる形状は最大4096、個々の型の構成要素（ネストした型引数を含む）は最大128とします。再帰的に型引数が増大するジェネリックモデル、file-local型、ref struct、ポインターはSI001で拒否します。通常の有限・非循環スナップショットを対象とします。
