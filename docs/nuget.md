# NuGetパッケージの配布・利用

安定版のnupkgは[GitHub Release](https://github.com/P-tan/StructuralInspection/releases)から取得する。添付されたSHA-256を確認し、ダウンロードしたnupkgをローカルNuGet Feedに配置して利用する。PublicリポジトリのRelease資産は公開される。NuGet.org・GitHub Packagesへの登録は行わない。プレリリースは原則配布しない。

ローカルFeedを追加する例：

```sh
dotnet nuget add source /path/to/local-feed --name structuralinspection
dotnet add package StructuralInspection --version 3.0.0
```

互換性保証はv3から開始する。CIは同一majorのRelease資産を基準に検証する。信頼できる実nupkgを別途保持している場合はSTRUCTURALINSPECTION_BASELINE_DIRで指定できる。承認済みソースのみのReleaseでは固定タグから再構築できるが、基準欠損・検証失敗は成功扱いしない。
