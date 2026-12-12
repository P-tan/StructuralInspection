# キーから項目をたどる書き方の検証

関連 #295。検証用の利用側コード。製品への直接マージや公開 API の承認は含まない。

## 調べること

現行の生成済みスコープに C# 14 の拡張プロパティを加えるだけで、`catalog.Prepare(peaks.ByKey(1).Area)` が使えるか。取得対象の指定と値を読む時期は変えない。行の条件を指定しない `peaks.Area` は、書式や比較規則を定義するための型付き項目のままにする。

## 再現方法

リポジトリのルートでビルドする。開発版をローカルで pack し、検査用の新しいキャッシュに復元する。nupkg は配布しない。

```bash
work=$(mktemp -d)
dotnet pack src/StructuralInspection -c Release -warnaserror -o "$work/feed"
project=eng/spikes/TreeFieldAccess/TreeFieldAccess.csproj
export NUGET_PACKAGES="$work/cache"
cat > "$work/nuget.config" <<XML
<configuration><packageSources><clear/><add key="local" value="$work/feed"/></packageSources></configuration>
XML
dotnet restore "$project" --configfile "$work/nuget.config" -warnaserror
dotnet build "$project" -c Release --no-restore -warnaserror
for tfm in net10.0 net11.0; do
    dotnet run --project "$project" -f "$tfm" -c Release --no-build
done
```

## 判定

拡張を除いた場合は FieldRow に Area がなく CS1061。拡張を加えた場合は .NET 10 / 11 ともに ID 1 の移動後に面積 120 → 135 だけを検出。欠損、All、Where も確認。ByKey の Export を標準の JSON 設定でシリアライズし、既存の Select とバイト単位で一致した。

呼び出し側の構文は成立する。既存の Select に委譲するので評価処理や永続形式を増やす必要はない。モデルごとに利用者が補助コードを保守する負担がある。自動生成を採用する場合、スコープ別の型とメンバーの増加、別アセンブリからの参照や using、同名の Binding との衝突、型の取り違え、深い入れ子、AOT とビルド時間を別途確認する。この例は一段の型付きリストを対象とし、自動生成の実装方式は未決定。
