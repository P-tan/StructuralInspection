# NuGet パッケージの導入

## 開発版 v4

開発版 4.0.0-alpha.1 は未配布です。サンプルを試すだけなら、.NET 10 / 11 SDK を用意して[README の実行例](../README.md#目的別の実行例) を参照してください。

別のアプリで v4 を使用する場合は、まずリポジトリのルートでパッケージを作ります。

```sh
dotnet restore src/StructuralInspection/StructuralInspection.csproj --source https://api.nuget.org/v3/index.json -warnaserror
dotnet pack src/StructuralInspection/StructuralInspection.csproj -c Release --no-restore -o artifacts -warnaserror
```

次に利用側のプロジェクトで、作成したパッケージのあるフォルダーを指定します。以下は新しいコンソールアプリの例です。`/path/to/StructuralInspection/artifacts` を実際の絶対パスに置き換えてください。

```sh
dotnet new console -n InspectionDemo -f net10.0 --no-restore
cd InspectionDemo
dotnet package add StructuralInspection --version 4.0.0-alpha.1 --source /path/to/StructuralInspection/artifacts
```

`Program.cs` に [QuickStart](../examples/QuickStart/Program.cs) の内容を入れ、`dotnet run -c Release --no-restore` を実行します。Source Generator と [Agent Skill](../skills/structuralinspection/SKILL.md) はパッケージに含まれます。本体は ValueCollections に依存しません。

`--source` の指定はそのコマンドだけに適用されます。別の環境でも復元する場合や他のパッケージも参照する場合は、利用側の NuGet 設定にローカルのパッケージソースを追加してください。開発中に同じ版番号で再ビルドしたパッケージを検証する場合は、古いキャッシュを参照しないように新しい `NUGET_PACKAGES` ディレクトリを指定して復元します。

## 安定版 v3.0.0

[GitHub Release](https://github.com/P-tan/StructuralInspection/releases/tag/v3.0.0) から nupkg を取得し、添付された SHA-256 を確認してローカルのパッケージソースに置きます。利用方法は [v3 の README](https://github.com/P-tan/StructuralInspection/blob/v3.0.0/README.md) を参照してください。

```sh
dotnet package add StructuralInspection --version 3.0.0 --source /path/to/local-feed
```

## 配布と互換性

NuGet.org、GitHub Packages、公開 CI Artifact には nupkg を配置しません。プレリリースは原則配布しません。

互換性保証はv3から開始する。CIは同一majorのRelease資産を基準に検証する。信頼できる実nupkgを別途保持している場合はSTRUCTURALINSPECTION_BASELINE_DIRで指定できる。承認済みソースのみのReleaseでは固定タグから再構築できるが、基準欠損・検証失敗は成功扱いしない。
