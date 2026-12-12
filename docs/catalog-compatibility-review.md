# 保存した項目を利用側の CI で検査する

[#150](https://github.com/P-tan/StructuralInspection/issues/150) と [#153](https://github.com/P-tan/StructuralInspection/issues/153) の検討資料。現行の公開 API で確認できることと、契約情報の追加が必要なことを分ける。新しい保存形式は定めない。

## 最小の利用例

計測器の流量を保存した画面を想定する。旧版は全チャンネルの一覧と、コード A の流量を使う。設定の復元に成功しても、同じ行を取り出せるとは限らない。たとえば文字列の照合を大小文字を区別する規則から区別しない規則に変えると、A が以前は該当しなかった a に一致する。

[利用側のテスト全文](../tests/StructuralInspection.Tests/CatalogConsumerCompatibilityTests.cs) は xUnit と StructuralInspection の公開 API だけで実行できる。通常のテストに次の三段階を組み込む。

1. リリース時の選択データを固定する。対象と繰り返しの完全修飾 ID、指定順、指定方法、キーの方式・版・値を残す。候補版の Export で正解を作り直さない。
2. 同じ設定で生成した実効カタログについて、旧設定を Restore し、項目と各繰り返しの型を固定した期待値と照合する。ネストした場合は外側から各 scope を確認する。
3. 取り違えやすい入力を使い、Read の到達結果と CompareStructure の変更を検査する。計算式と単位の変更に備え、入力から期待する数値もアプリで固定する。

```csharp
// Released は旧版の格納型、基本型、繰り返し種別、キー型を持つ。
Assert.Equal(Released, Describe(catalog));
var report = catalog.Restore(ChannelA);
var input = new Batch([new("a", 1, new(1.25m, null))]);
Assert.IsType<FieldValue.Missing>(Assert.Single(report.Read(input)));
```

リポジトリ内では次のコマンドで生成と Reflection の両経路を確認できる。

```sh
dotnet test StructuralInspection.slnx -c Release -warnaserror --filter FullyQualifiedName~CatalogConsumerCompatibilityTests
```

## 変更ごとの検出範囲

| 変更 | 旧選択の復元 | 利用側での追加検査 |
|---|---|---|
| 未知の項目、繰り返しの順序違い、ByKey のキー型・方式・版の不一致 | 失敗 | [エラー位置と参照](../tests/StructuralInspection.Tests/FieldSelectionSnapshotTests.cs) を検査 |
| キーが文字列から整数へ変更、または位置照合に変更 | All は成功し得る | FieldDefinition.Repetition の Kind と KeyType |
| 同じ格納型から取り出す基本値が decimal? から double? に変更 | 成功し得る | ValueType と BasicType を別々に照合 |
| キーの大小文字規則、値の丸め比較、状態の解釈、意味や単位の変更 | 成功し得る | アプリの契約 ID と境界例の Read / CompareStructure。型だけでは判定できない |
| CLR 名や親の変更 | 同じ ID と繰り返し契約なら復元可能 | [改名と明示移行の例](../tests/StructuralInspection.Tests/SavedReportTests.cs) で旧設定を固定 |
| 一度廃止した ID の再使用 | 復元できる場合もある | 全世代の ID 履歴と照合 |

この例で使う Type は同じテスト実行内の比較用である。CLR の型名を永続 ID にしない。参照型の null 許容性、許可する状態一覧、照合規則の意味は Type から確定できない。

## 全項目を継続検査する場合の提案

保存した選択のサンプルだけでは、利用者が自由に選べる全項目を網羅できない。全件の検査が必要なら、利用側の CI で旧契約と現行の実効定義を照合する一つの操作を優先して検討する。選択の復元と契約の比較は入力も診断の目的も異なる。

[検査用の定義の抽出](../tests/StructuralInspection.Tests/Compatibility/CatalogManifestBuilder.cs)、履歴検査と JSON の読み書きはテストプロジェクトに置く。配布する DLL には選択の保存・復元と、バリアント定義が参照する内部の値契約型が残る。通常の実行時の値取得はこの契約の指定を要求しない。検査には製品の実効定義を使い、固定した旧版のデータを維持する。

- [内部 Manifest](../tests/StructuralInspection.Tests/Compatibility/CatalogManifest.cs) は旧版の各葉について、欠落、値の契約、外側から順に並ぶ繰り返しの契約を検査できる。既存の固定選択に影響しない追加を許す。組み合わせたカタログでは内部の名前修飾を永続化せず、公開の FieldReference を基準にする必要がある。
- 格納型と基本型、格納値と基本値の null 許容性、状態、意味、単位、値の等価性、キー型・照合規則・符号化方式を分ける。実効定義から取得できない意味はアプリの宣言を求める。内部の値契約には型 ID が一つしかなく、宣言のない比較規則まで自動で検査できるわけではない。
- [廃止 ID の履歴検査](../tests/StructuralInspection.Tests/Compatibility/CatalogIdHistory.cs) は現状では Manifest の葉に限る。繰り返し自体やグループの ID を保証対象にする場合は別途履歴の範囲を決める。履歴に残す版と移行先をアプリで管理し、未知の参照に自動で別名を付けない。
- [内部スナップショット](../tests/StructuralInspection.Tests/Compatibility/CatalogManifestSnapshot.cs) の版と公開の FieldSelectionSnapshot の版は独立している。内部 JSON、比較の実装型、任意の関数を保存契約に含めない。Getter や Comparer の意味が等しいことは自動証明できない。

まず既存 API で利用側の固定例を検証し、カタログ全体の検査が必要な利用場面に限って公開範囲を判断する。診断で保証する範囲、過去版の読み取り、廃止 ID の扱いは公開前の判断事項として残す。
