# 開発版での初見検証

PR #327 の 63fd5c2aeea43d36325edd4f70947b328ae0a26f、4.0.0-alpha.1、ローカル nupkg の SHA-256 は `1340e19fac0c6a1c6e9ab3df8a7b587d5b35468e03a7ba273ec1d4500a8632b7`。SDK 11.0.101、Linux x64。独立した 2 セッションのエージェント（正確なモデルビルドは不明）へそれぞれ課題と同梱 Skill だけを渡し、初稿をそのまま使った。リリース直前には最終候補で再検証する。

| 課題と初稿 | 参照と判断 | 結果 |
|---|---|---|
| [規定の送液量](pump/task.txt)・[初稿](pump/Program.cs) | SKILL.md、results、entrypoints、projection、source-generator、presentation。保存媒体の指定はなく snapshot を直接復元 | 計算は左右各 1 回、40 → 42 の変更と表示行の双方から volume へ逆引き、Noise のみは 0 件 |
| [再帰する部品表](tree/task.txt)・[初稿](tree/Program.cs) | SKILL.md、source-generator、entrypoints、results。contracts、diagnostics、inspection、presentation も検索。ByIndex の引数順を ByKey の例から推定 | 定義の 3 段を列挙し、最初の子だけを保存・復元して 2 → 4 の差分を確認。親・孫と 2 番目の子だけなら 0 件 |

[実行ログ](results.txt)。各初稿を空のディレクトリに置き、[共通のプロジェクト](../Quality313/first/First.csproj) で復元・Release ビルドし、net10.0 と net11.0 の First.dll を実行した。資格情報を引き継がず、課題ごとに空の NuGet キャッシュと当該パッケージだけのローカル取得元を使用した。ビルドの警告・エラーは 0。初稿の API は対象コミットのもの。
