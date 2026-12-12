# リリース手順

[v4 公開前レビュー](v4-release-review.md) で変更点、検査範囲と移行手順を確認する。

[開発Harness](../AGENTS.md)と[NuGet設定](nuget.md)に従う。バージョン・変更履歴・品質ゲート・互換性検証を確認する。安定版majorにはeng/release-policy.jsonの明示承認が必要である。

安定版タグとGitHub Releaseを明示承認後に発行する。nupkg添付は別途承認したうえで、リリース専用Workflowをmainから実行し、既存の安定版タグと対応するコミットSHAを指定する。v3.0.0 の添付は完了済み。既存の eng/release-request.json は v4 の承認には使えない。Workflowは隔離されたタグのソースからrestore/build/test/packとパッケージ検証を行い、ReleaseへnupkgとSHA-256を添付する。既存資産は上書きしない。タグの上書きも禁止する。プレリリースは原則配布しない。

CIはpackとパッケージ検証を行うが、公開Actions ArtifactやNuGet.org、GitHub Packagesにnupkgを配置しない。PublicリポジトリのRelease資産は公開され、取得済みコピーは回収できない。

互換性保証はv3から開始する。同一majorの安定版Releaseのnupkgを基準にし、明示的に指定した信頼できる実nupkg（STRUCTURALINSPECTION_BASELINE_DIR）があれば優先する。v3.0.0のように先にソースのみリリースした場合、eng/release-policy.jsonで承認済みの固定コミットからのみ隔離再構築を許容する。実配布物と再構築物を区別し、取得・再構築・バージョン検証の失敗は成功扱いしない。安定版の初回添付時には対象タグを隔離したローカル作業ツリーからのみ除外して以前の安定版との互換性を検証する。リモートタグは変更しない。
