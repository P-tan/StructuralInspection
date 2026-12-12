# #313 の品質監査

2026-12-12 に Linux x64 で `fa6d6d8d14f229833ae9c3dc120a239017e321f3` を検証した。選択列の比較、遅延評価、投影、帳票の照合と、同梱 Skill を使った初稿の実行はすべて成功した。全行の計算列比較では、変更が少なくても比較結果が保持するメモリが大きい。重点変異テストでは 5 件が生存し、9 件は時間切れになった。

## パッケージと再現方法

- ローカルの `StructuralInspection.4.0.0-alpha.1.nupkg` の SHA-256 は `1208e8e8aaf4c422d6738aaa736aedbb1f4c865be6e7c56347e29159654c9bec`。パッケージの配布は行っていない。再ビルド時には日時等でハッシュが変わり得る。
- SDK 11.0.101、ランタイム 10.0.16 と 11.0.1 を使用。負荷測定は SDK 10.0.405、ランタイム 10.0.16。再実行には両 SDK と Python 3 が必要。
- 以下は記録を含むリポジトリのルートから実行する。候補に既存のローカルパッケージがあれば、最後のコマンドにそのディレクトリを指定すればよい。

```sh
audit="$PWD/eng/spikes/Quality313"
candidate="../quality313-candidate"
git worktree add --detach "$candidate" fa6d6d8d14f229833ae9c3dc120a239017e321f3
cd "$candidate"
project=src/StructuralInspection/StructuralInspection.csproj
dotnet restore "$project" -warnaserror
dotnet build "$project" -c Release --no-restore -warnaserror
dotnet pack "$project" -c Release --no-build -o artifacts -warnaserror
python3 "$audit/run.py" artifacts
```

[run.py](run.py) は使用するパッケージの SHA-256 を表示し、一時フォルダーで各プログラムを個別に復元し、警告をエラーとして Release ビルド・実行する。NuGet の取得元は指定の 1 パッケージだけで、キャッシュは実行ごとに空から始める。実行時の検査に違反すると終了コードが非ゼロになる。メモリ量は合否条件に含めない。監査時の `Program.cs` を保持し、比較検証 3 本のプロジェクト設定は [Check.csproj](semantics/Check.csproj) に共通化した。

## 同梱 Skill の初見評価

候補のクリーンな作業ツリーで pack 後に `python3 eng/skill_trial.py ../quality313-task` を実行すると、課題と同梱 Skill を新しいディレクトリに取り出せる。開発履歴を共有しない別セッションのエージェントに、この 2 点だけを渡した。モデルは監査担当と同じで、正確なビルド番号は不明。参照資料は `task.txt`、`skills/structuralinspection/SKILL.md`、`references/` の `results.md`、`entrypoints.md`、`projection.md` と `source-generator.md` の「選択を次回も使う」節。

[無修正の初稿](first/Program.cs) の SHA-256 は `356e3299d30ec127ca75612fb568d346f278ba6be2d7fb3c9f3be07b9272b2f0`。入力参照ごとの呼出回数を計算結果に影響しない検査用カウンターに記録し、保存媒体は使わず `Export()` の結果を直接 `Restore()` に渡した。[初回ログ](first/blind.log) のとおり、警告・エラーとも 0 件。両 TFM で送液量 40 → 42 が 1 件、Noise だけの変更が 0 件。差分と投影行から `volume` を逆引きでき、計算は左右各 1 回だった。再実行で確かめられるのは初稿の動作まで。安定版公開直前には最終候補で初見評価を別途行う。

## 比較と投影

[実行結果](semantics/output.txt) は .NET 10 の記録。各行の数は次の条件から決まる。

| 検証 | 条件 | 結果 |
|---|---|---|
| [列の選択と行順](semantics/Program.cs) | 生成・Reflection × 左右それぞれ 3 キーの重複なしの並び 16 通り（空を含む）× 7 種の列選択 | 3,584 組で変更列、可視性、HTML と Markdown が一致 |
| [遅延読み取り](semantics/lazy/Program.cs) | 生成・Reflection × 例外位置 0、1、63、64、65、127、128、129 | 16 件で短絡、並行時の例外の参照共有、失敗後の行と未選択の列の未評価を確認 |
| [Markdown](semantics/markdown/Program.cs) | 改行、記号、空白、日本語など 20 文字から 3 文字を全列挙 | 8,000 件で旧方式のエスケープ結果と一致。外部ライターと文字列出力も HTML、Markdown ともに一致 |

列選択では同じパッケージに `WithComparer` で既定の等価性を明示した通常経路を比較対象にした。旧版バイナリとの比較は行っていない。変更のみと全行の両投影を検証し、左右いずれを優先する場合も、非優先側だけの行を次の対応行の前へ挿入した期待順と照合した。帳票のレイアウトは 3 種を順番に、優先側は交互に採用した。

## 入れ子の計算列と再表示

[測定コード](stress/Program.cs) は 1 組 512 行、片側 16 組と 64 組の入力をキーで照合する。4 組ごとに行 ID 1 と 512 の値を 1 増やし、元列と `ExtendElement` で追加した 3 倍の計算列を調べた。[全 6 条件の測定値](stress/output.txt) のうち、片側 32,768 行の結果を示す。

| 対象 | 変更数 | 計算回数（両側） | 比較時の割当 MB | 比較後の保持増 MB |
|---|---:|---:|---:|---:|
| raw 元列の全行 | 32 | 0 | 170.92 | 58.08 |
| all 計算列の全行 | 32 | 65,536 | 275.28 | 92.53 |
| key 計算列の各組 ID 512 | 16 | 128 | 3.77 | 0.38 |

キー指定で計算量は減ったが、3 条件とも行キーを 65,536 回読んだ。未選択の列の Getter は 0 回。全 6 条件で変更の種類、両キー、前後値を検査し、差分を再列挙、同じ投影を HTML と Markdown に各 2 回出力した。再表示の出力は同じで Getter の再評価はなかった。

片側 2,048 行で予熱後、各条件を 1 回測定した。MB は 10⁶ B。`compare_B` は比較生成から `HasChanges`、`Changes` の配列化まで、`render1_B` と `render2_B` は両形式の合計（初回は投影生成を含む）で、いずれも実行スレッドの割当量。入力と選択を保持し、比較前の `GC.GetTotalMemory(true)` との差を比較直後、表示後、比較結果解放後に測った。解放後の `residual_B` は GC の揺らぎで負にもなる。ピークメモリ、長期リーク、性能保証は判定できない。

## 依存関係と重点変異テスト

[依存関係の監査結果](deps.json) では、本体、生成器、テストの 3 プロジェクトについて NuGet.org の脆弱性情報と照合し、推移的依存を含め該当項目が報告されなかった。測定日時点の照合結果であり、未登録の脆弱性は検知できない。

候補の作業ツリーで実行する。ソリューションの復元にはテスト用の `ValueCollections` 1.0.0 も必要で、利用可能な承認済みの取得元またはローカルキャッシュを使う。変異テストには Stryker.NET 5.2.0 の `dotnet-stryker` を PATH に置き、`quality-cost-results` がまだ存在しない作業ツリーを使う。

```sh
dotnet restore StructuralInspection.slnx -warnaserror
dotnet package list --project StructuralInspection.slnx --no-restore --vulnerable --include-transitive --source https://api.nuget.org/v3/index.json --format json
python3 eng/quality_cost_audit.py --stryker "$(command -v dotnet-stryker)"
```

[集計と全未検出位置](summary.md) は監査用スクリプトの JSON 集計に基づく。初回ログと監査出力のファイル名は相対パスに正規化した。対象は `CompareStructure` と位置照合、`AlignSlots`、`EnumerateChanges`、投影の可視性判定。Release、net10.0、VSTest、Standard、単一並列、カバレッジ選択無効、追加タイムアウト 20 秒。選択テストは 127 件、実時間 755.78 秒。両引数の null 検査を削る既知の 2 変異は検出した。

| 実行可能 | Killed | Survived | Timeout | NoCoverage | CompileError | Ignored |
|---:|---:|---:|---:|---:|---:|---:|
| 113 | 99 | 5 | 9 | 0 | 853 | 3,198 |

時間切れを検出数に含めず、99 / 113（87.61%）。9 件すべてが `InspectionComparison.cs` の位置照合ループで、時間切れの原因は個別に確定していない。コンパイル不能と除外には対象範囲外の変異や Stryker の Safe Mode による除外が含まれる。全製品コードの検出率は測定していない。

生存 5 件について、キーが一意で等価性とハッシュが整合する有効な入力を前提に、元の処理と変異後の結果をコード上で比較した。以下は公開結果が変わらないと考えた理由であり、検出数には加算しない。

| ファイルと行（対象コミットの `src/StructuralInspection/V3`） | 置換と評価 |
|---|---|
| KeyedIndex.cs 62 | 同じ位置でも辞書を引く。キーの一意性から同じ位置が返り、照合コストだけが変わり得る。 |
| KeyedIndex.cs 67 | `j <= i` まで初期化しても、直後の `mapping[i] = old` が最後の値を上書きする。`i` は配列の範囲内。 |
| KeyedIndex.cs 72 | `old <= previous` に変更。対応済みの元位置は重複せず、未照合の負値は判定前に除外するので等号は成立しない。 |
| KeyedIndex.cs 75 | 全件照合時に長さ 0 の配列を新規確保する。削除位置の件数と内容は同じで、割当量が変わり得る。 |
| ProjectionEngine.cs 236 | `position <= maximum` に変更。表示された対応行の元位置は一意で、過去の最大位置との等号は成立しない。 |

## 競合比較の再実行

同じ fa6d6d8 のローカル測定。[比較表](competitors/summary.md)、[SI v4 基準の相対値と絶対値](competitors/v4-relative.csv)、[実行順 A](competitors/forward.md)、[実行順 B](competitors/reverse.md)、[バージョンとパッケージハッシュ](competitors/dependencies.json)。他の検査と並行して測ったため時間の揺れが大きい。再現手順と意味の異なる処理の確認用で、公開版の順位や採用判断に用いない。[GitHub の測定ジョブ](https://github.com/P-tan/StructuralInspection/actions/runs/48970875080) は成功したが、成果物を取得できなかったため、その結果を転記した表ではない。

リポジトリのルートで別の作業ツリーを用意し、再現スクリプトにこの測定の版を渡す。

```sh
target=$(mktemp -d)
git worktree add --detach "$target/si" fa6d6d8d14f229833ae9c3dc120a239017e321f3
cp eng/spikes/Quality313/competitors/dependencies.json "$target/si/benchmarks/CompetitorComparison/"
cd "$target/si"
bash benchmarks/CompetitorComparison/reproduce.sh "$target/output"
python3 benchmarks/CompetitorComparison/report.py --from-run "$target/output"
```
