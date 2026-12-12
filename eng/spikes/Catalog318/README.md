# 属性から生成する定義の共有と、型付き項目への初回アクセス

[#318](https://github.com/P-tan/StructuralInspection/issues/318) / [製品 PR #319](https://github.com/P-tan/StructuralInspection/pull/319)。変更前 [8aa42ba](si-main.txt)、変更後 [fd038dc](si-scopes.txt)。Linux x64、SDK 11.0.101、.NET 10.0.16、Release。初回取得、2 回目以降の取得、利用側での再利用を区別した。

## 何を共有するか

同じモデルの属性に基づく項目の定義と索引は共通でよい。`CreateFieldCatalog()` で取得するカタログは、別々の機能で同じモデルを使っても、変更がどのカタログの選択に由来するかを識別する。このため定義だけを共有し、逆引きに使う印は個別に保持する。明示的な設定、別の ID、動的な定義には既定の定義を流用しない。選択、入力、値、変更を型ごとに保存する仕組みも設けない。

同じカタログをアプリで使い回せば、インスタンスの再取得も必要なくなる。

```csharp
private static readonly FieldCatalog<Document> Catalog = Document.CreateFieldCatalog();
private static readonly PreparedFieldSelection<Document> Areas =
    Catalog.Prepare(Document.Fields.Peaks.All().Area);
```

`Document.Fields` はコンパイラーが型を検査できる指定を作る。入力前に設定を反映した項目をたどるときは `Catalog.GetChildren()` を使う。生成コードにあるメンバーでも、実際のカタログでは除外され得る。これらの二つをモデル別の派生クラスにまとめると、設定や View の合成後にどのプロパティが存在するかを静的に表せない。今回は共通の `FieldCatalog<TSource>` と生成した型付き指定の組を維持した。

## 結果

同じ型を左右で使う 8 段の二分木、767 項目。各操作に対する実行スレッドの割当量を B 単位で示す。GC 後の保持量ではない。型付きグループとカタログの取得は別の操作。

| 操作 | 変更前 B | 変更後 B |
|---|---:|---:|
| Model.Fields.Node を最初に取得 | 14,304 | 24 |
| 続けて左端の Value まで開く | 104 | 296 |
| 右端の Value まで開く | 104 | 296 |
| 左端の Value を再取得 | 0 | 0 |
| 既定のカタログを最初に取得 | 151,688 | 151,592 |
| 同じ型で既定のカタログを再取得 | 74,224 | 168 |
| アプリが保持したカタログを参照 | 0 | 0 |

親の初期化で全グループを作っていたため、変更前は子への初回アクセスの追加費用が小さかった。変更後は必要になった枝で初期化する。全経路を使う場合の優位は保証しない。この例で生成した C# は 304,498 → 337,030 B、利用側の DLL は 166,400 → 170,496 B。コード量と型数を減らす変更ではない。初回構築の費用は残り、共有された定義は生成スキーマと同じ寿命になる。生成コードの規模に関する制限も維持する。

小さい定義もすべて遅延展開する案は [別の対照試験](https://github.com/P-tan/StructuralInspection/tree/3e2db7f/eng/spikes/CatalogAllSizes) で失敗した。小さい定義では直接索引、大きい定義では必要な経路の展開を使う。[.NET 10](final318-net10.0) / [.NET 11](final318-net11.0) の API 性能検査はそれぞれ 105 件。予熱後の再取得だけを測ると初回構築の回帰を見逃すため、明示的に空の設定を渡す構築の検査も残した。

## 再現

記録のあるリポジトリのルートから次を実行する。ビルド順や JIT、環境により数値は変動し得る。

```bash
base=$(mktemp -d)
for target in 8aa42bab3efbf2648a9052c5cfbcc7d48191731e fd038dc1f17aed5556458158ba081e55162e25a5; do
  root="$base/$target"
  git worktree add --detach "$root" "$target"
  dest="$base/probe-$target"
  mkdir "$dest"
  cp eng/spikes/Catalog318/{ScopeCost.csproj,Program.cs} "$dest"
  dotnet build "$dest/ScopeCost.csproj" -c Release -warnaserror -p:TargetRoot="$root" -p:EmitCompilerGeneratedFiles=true
  dotnet "$dest/bin/Release/net10.0/ScopeCost.dll"
  wc -c "$dest/bin/Release/net10.0/ScopeCost.dll"
  find "$dest/obj/Release/net10.0/generated" -name '*.cs' -printf '%s\n' | awk '{s+=$1} END {print s}'
done
```

## 実パッケージの再検証

fd038dc のローカルパッケージ 4.0.0-alpha.1、SHA-256 は `2c57ed91624eaf013b1d663eac1f992c50215e3d9dc3900cb42eac7f78ddc445`。[前回の課題 2 件と部品表](../Catalog314/README.md) を初稿のまま .NET 10 / 11 で再ビルド・実行し、すべて合格。初見試験を新たに実施したものではない。[独立検証](../Quality313/run.py) の 3,584 通りの比較、遅延と並行評価、8,000 通りの文字列、負荷 6 条件も合格した。
