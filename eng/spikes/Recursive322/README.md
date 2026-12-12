# 再帰する部品表から、指定した段までの項目を選ぶ

**推奨案**。自動カタログの既定の再帰拒否を保ち、利用者が指定した型の出現回数を経路ごとに制限する。親部品、子部品、孫部品を選ぶときは 3 段と指定する。通常の構造比較は引き続き、その先の部品も比較する。

ここで検証したのは項目定義の有限化。公開 API の追加、生成コードの変更、製品への組み込みは行っていない。

## 利用イメージ

次は承認前の設定案。各段で同じ項目名を使える。段とキーは別々に指定する。例えば親部品の直下の ID 2、その直下の ID 7 の数量を比較する。

```csharp
var builder = InspectionConfiguration.CreateBuilder();
builder.For<Part>().CatalogLevels(3); // 仮のメソッド。親部品を 1 段目に数える。
var catalog = Part.CreateFieldCatalog(builder.Build());

// 画面では GetChildren() で開いた項目の Reference を取得する。
FieldReference Item(string id) => new(catalog.Id, new(id));
var parent = Item("auto:m:Children");
var child  = Item("auto:m:Children/e/m:Children");
var amount = Item("auto:m:Children/e/m:Children/e/m:Quantity");
var report = catalog.Prepare(new FieldSelection(amount,
    ElementSelector.ByKey(parent, 2), ElementSelector.ByKey(child, 7)));
var prior = report.Read(before).Single();
var changes = report.CompareStructure(before, after).Changes;
var saved = report.Export();
```

[実行コード](Program.cs) は試験専用の `FiniteCatalog.Create<Part, Part>("parts", 3, reflection)` でカタログを作る。保存した選択は、同じ ID とキー規則の 12 段のカタログに復元できる。2 段に縮めたカタログへの復元は失敗する。段数の指定自体はスナップショットに含めない。

## 検証結果

起点 767dc31、Linux x64、SDK 11.0.101。[結果](result.txt)。.NET 10.0.16 と 11.0.1 の生成・Reflection の両方で確認した。

- 孫の数量を 40 → 42 と変更すると、選択比較が 1 件の変更を返す。逆引きした参照は孫の数量に一致。ひ孫だけを変更した場合は直接比較にだけ変更が出る。
- 親のキーが見つからない場合は Missing、途中の単一の親が null なら NullAncestor。循環は選択した経路から到達したときに例外になる。
- 3 段では Fields が 10 項目。GetChildren で一覧と要素を順にたどる。12 段は 46 項目になり、既存の共有グラフを使う。両経路でスナップショットを JSON 往復後に相互復元した。
- 型を指定した回数に達したら、それ以上の対象への参照と、その参照だけを反復する一覧は定義に含めない。対象外の兄弟の深い階層や固定 ID は残る。再帰させる型自身に付けた絶対 FieldId は、複数回現れれば重複エラーになる。
- 0 段、制限されていない別の再帰、構造の上限 256 段を超える部品表の 129 段、Int32.MaxValue を超える二分木の 31 段を拒否した。部品表 128 段の定義は構築できた。
- 再帰二分木は 21 段で 4,194,301 項目。左端の値 42 を指定して取得した。次表は .NET 10 のカタログ構築中のスレッド割当量。12 段で各経路を予熱し 1 回ずつ測定。実データ、全列挙、GC 後の保持量は測っていない。

|段数|論理項目数|生成 B|Reflection B|
|---:|---:|---:|---:|
|10|2,045|104,672|111,336|
|15|65,533|145,848|154,432|
|21|4,194,301|187,504|198,392|
|26|134,217,725|223,408|236,216|

## 方式の比較と制約

[試作](FiniteCatalog.cs) は型とメンバーの設定を反映した定義から、同一の解決関数と残り段数の組を共有する有限の有向非巡回グラフを作る。既存の CatalogPlan と SharedCatalogGraph にそのまま渡せる。実データの評価、キー索引、変更の判定、保存は既存の実装を使う。試験用アセンブリから内部バインダーを呼び、生成側ではコンパイラーが付けた記述子の名前を調べるためだけに Reflection を使う。Native AOT は未検証。

- 無制限のノード共有も、型と経路を分ければ構想できる。ただし同じ型が何段でも続くと、全経路を表す有限の Fields.Count と両立しない。ノード定義一覧に変えると、親参照、選択 UI、ID からの逆引きで経路を別に扱う契約が必要になる。
- 現行の Define でも必要な段を手動で登録できる。追加 API を避けられ、段ごとに異なる固定 ID や計算を持てる。モデル由来の全項目を毎段登録するコストがある。
- 型ごとの有限化は事前に深さを決める用途向け。この試作は 1 種類の再帰するオブジェクト型を対象とする。複数の再帰型を同時指定する場合の組合せ数、対象を含む中間グループが空になる場合、自己参照するコレクション型や辞書のキーだけを残すかどうかは未確定。切り捨てた枝は保存時の参照解決からも外れるため、暗黙の段数は設定しない。
- 再帰経路を C# のプロパティでたどる生成 API は別の検討事項。ここで確認したのは GetChildren と実行時の FieldReference からの選択。

## 再現

このディレクトリで、リポジトリの復元元を設定した環境から実行する。既存のテスト用内部アクセスを使い、ソースとジェネレーターをプロジェクト参照する。

```sh
dotnet restore Probe.csproj -warnaserror
dotnet build Probe.csproj -c Release --no-restore -warnaserror
dotnet run -c Release -f net10.0 --no-build
dotnet run -c Release -f net11.0 --no-build
```
