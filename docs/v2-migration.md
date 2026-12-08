# v1.0からv2への移行

v2は破壊的変更を許容する次期majorであり、v1のソース・バイナリ互換性は保証しません。既存の公開済みv1.0.0は変更しません。現時点の配布はalphaのCI Artifactのみです。安定版を使用するにはリリース承認を待ってください。

## モデルと比較

GenerateInspectionによる型付き拡張メソッドの基本形と、遅延IEnumerable<Change>は維持します。v2ではclass、struct、interfaceの宣言型を基準とし、public読み取り可能なインスタンスプロパティとフィールドを展開します。一般のstructを暗黙のScalarとしません。ドメインのEqualsで比較する必要がある場合はInspectionAtomicを指定します。実行時派生型を暗黙に走査しません。任意のIEnumerableや未知のコレクションポリシーは非対応です。

Generatorを使用しない場合はReflectionInspection.Inspect<T> / Diff<T>を明示的に呼び出します。GeneratorからReflectionへの暗黙のフォールバックはありません。InspectionOptionsは型付きBuilderで生成する不変スナップショットです。同一Optionsを再利用するとPlanキャッシュを利用できます。

## 結果モデル

GroupKindはObject、Sequence、KeyedSequence、Map、Setの5種類です。MultiMapはMap of Set、PriorityQueueは位置比較するElement/PriorityのObject列です。Member.IdはローカルID（既定はメンバー名）で、宣言型名や表示名を含めません。Member.OriginalNameとDeclaringTypeは補助メタデータです。旧パス文字列を永続化している場合は変換が必要です。

ScalarとElementの比較は宣言ドメインと有効Comparerを保持します。手動構築では `Scalar.Create<T>(value)`、`Element.Create<TKey>(key)`、`Element.CreateSetElement<T>(value)`、`Group.CreateKeyed<TKey>(kind, children)` を使用してください。旧objectコンストラクターは型なし構築として残っていますが、型付きノードと同値とは限りません。型付き結果との比較に混在させないでください。結果は元スキーマの完全な復元形式ではありません。空MultiMapの存在しない内部Setの既定要素型は区別しません。

ChangeはAdded、Removed、Modified、Reorderedの4種類です。パターンマッチでペイロードを取得できます。基底型のKind、Before/After、BeforeIndex/AfterIndexは読み取り専用の利便性APIとして保持します。Reorderedは残存キーの相対順序を表し、移動操作の集合ではありません。

```csharp
foreach (var change in before.Diff(after))
{
    switch (change)
    {
        case Added added:
            Console.WriteLine(added.After);
            break;
        case Removed removed:
            Console.WriteLine(removed.Before);
            break;
        case Modified modified:
            Console.WriteLine($"{modified.Before} -> {modified.After}");
            break;
        case Reordered reordered:
            Console.WriteLine(reordered.AfterOrder);
            break;
    }
}
```

## 表示

PresentationContextは数値等のCultureとリソースのUICultureを分離します。GetScalarDisplayは真のScalar ModifiedでBefore/AfterとHasDisplayCollisionを返します。表示衝突時に標準表示へ自動フォールバックしません。生の値と差分は保持し、警告や別表記は利用側で決定してください。表示階層のみ省略するには空Memberラベルを用います。実際のGroupやPathは変更しません。

## 対応境界

明示的な複合キーは単一・2成分まで（属性では単一）。一般構造型のStructural切替は生成可能な代替Descriptorに限ります。既知非Object形状を通常Objectとして展開するStructural指定は、型固有の比較意味論を維持するため意図的に非対応です。多次元配列、任意の独自コレクションアダプター、構造自体のFlattenも対応範囲外です。ReflectionのNative AOT・trimmingは保証しません。GeneratorのAOTは実配布パッケージのConsumerで検証しています。詳しくは[現行設計仕様](design.md)を参照してください。

性能上は既定Generatorを優先し、必要に応じて設定付きGeneratorやReflectionを選択してください。[配布パッケージ性能比較](../benchmarks/PackageComparison/README.md)に測定条件とトレードオフを示します。

## 多言語表示名の既定設定

InspectionResourceでアセンブリ・型の既定リソース型とKeyPatternを指定できます。既定キーは{Type}_{Member}。InspectionResourceKeyで個別に上書きできます。DisplayAttributeは従来どおりです。SI004は廃止、SI003は任意登録した同名ニュートラルresxの検証に限定し、部分翻訳と別アセンブリのリソース型を許容します。詳細は[利用ガイド](usage.md)。
