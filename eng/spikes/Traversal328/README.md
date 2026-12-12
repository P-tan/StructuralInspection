# 選択画面で親・祖先・子孫をたどる

対象は 63fd5c2。利用側の [拡張メソッド](Traversal.cs) と [実行例](Program.cs) で検証した。製品の変更は含まない。

## 使い方と提案

一覧から選択済みの面積へ戻る。保存した ID が `area` のような明示 ID でも、親の文字列を推測せずに表示経路を復元できる。

```csharp
if (!catalog.TryGetField(area, out var field)) return;
var breadcrumb = catalog.GetAncestors(area).Reverse().Append(field);
var names = breadcrumb.Select(x => x.GetDisplayName(context));

if (field.Parent is { } reference && catalog.TryGetField(reference, out var parent))
    Console.WriteLine(parent.GetDisplayName(context));
```

- 子は `GetChildren(parent)`。最上位を開くときは引数を省略する。
- 祖先は `GetAncestors(reference)`。自身を除き、直近の親から最上位へ進む。最上位なら空。親だけを定義として得る場合は `GetAncestors(area).FirstOrDefault()` でも済む。専用の GetParent は増やさない。
- 子孫は `GetDescendants(FieldReference? parent = null, int? maxDepth = null)`。自身を除き、各親の直下を GetChildren と同じ順で深さ優先にたどる。直下が 1、0 なら空。全体は `GetDescendants()`、全体の深さ指定は `GetDescendants(maxDepth: 2)`。既存の EnumerateFields と用途が重なるので採用時は置き換える。入力値や実際の行を列挙する操作は含まない。
- 不明な参照と負の深さは呼び出し時に拒否。深さ 0 でも不明な親は拒否する。反復処理は明示的なスタックを使う。

一覧の全単一値を選ぶ場合も同じ操作を使える。各項目に必要な繰り返しだけを外側から順に組み立てる。下記は値の変化を追跡するため全要素を照合する例。画面で特定のピークだけを選ぶ場合は、その範囲に対応する All を ByKey に替える。

```csharp
var selected = catalog.GetDescendants(measurements)
    .Where(field => field.Kind == FieldKind.Scalar)
    .Select(field => AllValues(catalog, field)).ToArray();
var prepared = catalog.Prepare(selected);
```

## 再帰する枝

試作は公開情報だけで実装したため、カタログ全体の IsRecursive が真なら深さ省略を即時拒否する。再帰するフォルダーと有限の測定が並ぶ例では、有限の測定を選んだときでも深さ指定が必要になる。実行例では `GetDescendants(sample, 3)` で一覧、要素、面積、高さの 4 定義を確認した。

製品では、開始位置から再帰に到達できる場合だけ深さを必須とする案を推奨する。有限枝の使用者が別の枝の変更で呼び出しを修正せずに済む。内部では定義グラフの各ノードで構築中の祖先に戻る辺または再帰へ到達する子を検出し、親へ伝播できる。合成後は再帰する View の追加先とその祖先、追加した View 内の枝も区別する必要がある。枝ごとの判定と合成はこの試作では未検証。表示ラベル、文字列の接頭辞、CLR 型の一致から判定しない。

## 再現と結果

この試作ディレクトリを 63fd5c2 の `eng/spikes/Traversal328` に置き、リポジトリのルートで実行する。

```sh
dotnet build eng/spikes/Traversal328 -c Release -warnaserror
for tfm in net10.0 net11.0; do
    dotnet eng/spikes/Traversal328/bin/Release/$tfm/Traversal328.dll
done
```

SDK 11.0.101、Linux x64、.NET 10.0.16 と 11.0.1。Release ビルドは警告・エラーとも 0 件。両環境とも生成・Reflection で `Peaks / Item / Area` を表示し、合計 4 経路で成功。明示 ID、相対深度、一覧内の単一値の選択、42 → 43 の変更 1 件、再帰を含む定義での深さ制限、負の深さと未知の参照の拒否を確認した。
