# 同じモデルを左右の枝で使うときの型付き項目

`TypedFields = true` のとき、たとえば装置の構成が左右で同じなら、左右の型付き項目は同じ型定義を共有できる。どちらの枝を開いたかは、取得したオブジェクトが持つ。次の二つは異なる項目として選択・保存できる。

```csharp
var left = Equipment.Fields.Left.Pump;
var right = Equipment.Fields.Right.Pump;
var selection = Equipment.CreateFieldCatalog().Prepare(left.FlowRate, right.FlowRate);
```

- 普通のグループが複数の場所から参照され、配下がグループと単一値だけで完結するときに共有する。開いた枝の子だけを初回アクセス時に生成する。自動 ID は親からの経路、明示 ID は指定された文字列を使う。明示 ID の重複は引き続きエラーになる。
- 一覧を含むグループや一覧の内側では経路別の型を維持する。これにより、左の一覧を絞り込む条件に右の一覧の列を渡す誤りをコンパイル時に検出できる。こうしたモデルでは生成量が増え、型の展開上限に達し得る。再帰する定義も共有対象外。
- この変更は開発版で生成する補助型の名前と戻り型に影響する。たとえば `LeftScope` をコードに明記している場合は `var` に置き換え、モデルと呼び出し側を再ビルドする。プロパティの連鎖や保存する項目 ID は維持する。

## 生成量の確認

二分木の左右に同じ型を置き、最下層には `int Value` 一つを置いた。10 段の例では生成されるカタログのソースが約 99% 減った。20 段でも選択するコードをコンパイルできた。

| 分岐の段数 | 変更前の生成 C# (B) | 共有後の生成 C# (B) | 変更前の利用側 DLL (B) | 共有後の利用側 DLL (B) |
|---:|---:|---:|---:|---:|
| 5 | 40,594 | 6,518 | 33,792 | 18,944 |
| 8 | 327,440 | 9,551 | 173,568 | 25,088 |
| 10 | 1,323,792 | 11,581 | 672,768 | 28,672 |
| 20 | SI001 | 21,771 | 生成なし | 48,640 |

比較元は 767dc31。Linux x64、.NET SDK 11.0.101、net10.0、Release。生成 C# はカタログのファイルのみ、DLL はモデルと生成コードを含む利用側アセンブリ全体。実行時の保持量や Native AOT の出力サイズはこの測定からは判断できない。生成量が減っても、カタログを全列挙するとすべての経路を訪れる。

### 再現手順

両版のリポジトリ直下にそれぞれ空の `.measure` ディレクトリを用意し、次を `Binary.csproj` としてその中に保存する。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
    <CompilerGeneratedFilesOutputPath>obj/generated</CompilerGeneratedFilesOutputPath>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../src/StructuralInspection/StructuralInspection.csproj" />
    <ProjectReference Include="../src/StructuralInspection.Generator/StructuralInspection.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
```

そのディレクトリ内で Bash から実行する。変更前は 20 段で生成上限に達する。

```bash
set -eu
dotnet restore -warnaserror
for n in 5 8 10 20; do
  (
    echo 'using StructuralInspection; [GenerateFieldCatalog("tree", TypedFields = true)] public partial record Root(Level0 Node);'
    for ((i=0; i<n; i++)); do
      j=$((i+1))
      echo "public sealed record Level$i(Level$j Left, Level$j Right);"
    done
    echo "public sealed record Level$n(int Value);"
  ) > Binary.cs
  dotnet build --no-restore -warnaserror -c Release
  wc -c obj/generated/*/*/*FieldCatalog*.cs bin/Release/net10.0/Binary.dll
done
```
