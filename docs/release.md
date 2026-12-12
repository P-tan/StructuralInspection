# リリース手順

[v4 公開前レビュー](v4-release-review.md) で変更点、検査範囲と移行手順を確認する。

## 版を一度だけ指定する

[Directory.Build.props](../Directory.Build.props) の `Version` を正本とする。版を変えるときは `CHANGELOG.md` の「未リリース」に変更内容を書き、次の版を決めた後、リポジトリのルートで `python3 eng/set_version.py <次の版>` を実行する。続けて `python3 eng/validate.py` と `git diff` で内容を確認する。

このコマンドは既存の版順と安定版 major の承認条件を確認し、`Version` を更新して「未リリース」の直下に新しい版の見出しを挿入する。既存の版の記録を保ち、同じ版での再実行は何も変更しない。承認記録・タグ・Release・配布には触れない。実測結果や移行履歴に記載した過去の版はそのまま残す。

| 本体の項目 | 決定方法 | 例 |
|---|---|---|
| PackageVersion | Version をそのまま使用 | 4.2.3-rc.1 |
| AssemblyVersion | major.0.0.0 | 4.0.0.0 |
| FileVersion | major.minor.patch.0 | 4.2.3.0 |
| InformationalVersion | SDK が版と取得可能なソースのリビジョンを記録 | 4.2.3-rc.1+コミット SHA |

確認には `dotnet msbuild src/StructuralInspection/StructuralInspection.csproj -getProperty:PackageVersion,AssemblyVersion,FileVersion` を使う。開発版の導入手順と CI もプロジェクトから版を取得する。

## 公開候補の性能と機能を確認する

1. [同一ランナーでの性能監査](../.github/workflows/v4-paired-performance.yml) を候補のブランチで実行する。比較用の v4 コミットを指定すれば直近の基準との差を確認できる。未指定時の基準は[測定手順](../benchmarks/V4PairedComparison/README.md#公開前の回帰検出)を参照。
2. [API ごとの時間比と割当量の検査](../benchmarks/V4ApiCosts/README.md) を両 TFM で実行する。固定した上限に対する結果と、直前の版からの変化を併せて確認する。生成・Reflection の比較、選択・計算列・表示に関するレポートを読む。警告の有無と測定の成否を区別し、時間と割当量の回帰候補を調べ、対象 SHA・条件・結果を [#125](https://github.com/P-tan/StructuralInspection/issues/125) に残す。
3. [競合比較](../.github/workflows/competitor-comparison.yml) の機能観察と正順・逆順の測定を見直す。スキップ、例外、意味の異なる差分を区別する。変更があれば[比較表](v4-competitors.md) と [#145](https://github.com/P-tan/StructuralInspection/issues/145) を更新する。
4. README から導入手順を辿り、例を実行して説明どおりの差分になることを確かめる。対象版と変更履歴を照合する。両 TFM の実パッケージ利用テストで本体 DLL の版を検証する。

## 公開直前の Agent Skill 検証（必須）

毎回、タグを作る前に公開対象の版とコミットを固定し、次の 2 項目を確認する。開発中の評価結果は参考資料に限る。

- [ ] **パッケージの検証**。対象 SHA の CI 成功を確認する。クリーンな作業ツリーで同じ SHA から Release ビルドと pack を行い、下記のコマンドで検証する。実パッケージの収録内容、復元・配置、参照先、コード例のビルドと実行を確認する。
- [ ] **初見での利用検証**。[独立評価の手順](../eng/skill-evaluation/README.md#公開直前の独立評価) に従う。新規セッションのエージェントが同梱 Skill から必要な資料を選び、同じパッケージで課題を解けることを確認する。通常 CI の成功や正解例の実行だけでは完了しない。

```sh
dotnet restore StructuralInspection.slnx -warnaserror
dotnet build StructuralInspection.slnx -c Release --no-restore -warnaserror
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-build -o artifacts -warnaserror
python3 eng/validate.py --package
python3 eng/skill_trial.py ../skill-trial
```

最後のコマンドは評価資料を新規ディレクトリに準備する。初見評価は別途行う。リリース Issue に版、コミット SHA、実パッケージの SHA-256、CI リンク、初見評価の結果を記録する。未実施・結果不明・失敗が残る場合はタグ作成と公開を止める。修正や候補 SHA の変更後は新しい候補で両方を再検証する。検証完了後も、公開とパッケージ添付にはそれぞれ明示承認が必要。

## バージョンと配布の承認

[開発Harness](../AGENTS.md)と[NuGet設定](nuget.md)に従う。バージョン・変更履歴・品質ゲート・互換性検証を確認する。安定版majorにはeng/release-policy.jsonの明示承認が必要である。

安定版タグとGitHub Releaseを明示承認後に発行する。nupkg添付は別途承認したうえで、リリース専用Workflowをmainから実行し、既存の安定版タグと対応するコミットSHAを指定する。v3.0.0 の添付は完了済み。既存の eng/release-request.json は v4 の承認には使えない。Workflowは隔離されたタグのソースからrestore/build/test/packとパッケージ検証を行い、ReleaseへnupkgとSHA-256を添付する。既存資産は上書きしない。タグの上書きも禁止する。プレリリースは原則配布しない。

CIはpackとパッケージ検証を行うが、公開Actions ArtifactやNuGet.org、GitHub Packagesにnupkgを配置しない。PublicリポジトリのRelease資産は公開され、取得済みコピーは回収できない。

互換性保証はv3から開始する。同一majorの安定版Releaseのnupkgを基準にし、明示的に指定した信頼できる実nupkg（STRUCTURALINSPECTION_BASELINE_DIR）があれば優先する。v3.0.0のように先にソースのみリリースした場合、eng/release-policy.jsonで承認済みの固定コミットからのみ隔離再構築を許容する。実配布物と再構築物を区別し、取得・再構築・バージョン検証の失敗は成功扱いしない。安定版の初回添付時には対象タグを隔離したローカル作業ツリーからのみ除外して以前の安定版との互換性を検証する。リモートタグは変更しない。
