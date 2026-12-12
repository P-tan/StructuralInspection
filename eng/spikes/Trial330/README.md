# 再帰する部品表でのツリー探索

[PR #330](https://github.com/P-tan/StructuralInspection/pull/330) の 5e7dc87e787eccfc9c935c1191e083254c56298a。開発版 4.0.0-alpha.1、ローカル nupkg の SHA-256 は `33b85eb5814a139e07933bb4f2b20b5e62e68b180edc2d1a24d6eae8d7e17c11`。SDK 11.0.101、Linux x64。

[前回](../Trial327) の後、探索操作と ByIndex の説明を更新。[課題](task.txt) と同梱 Skill のみを別の初見エージェントに渡した（モデルの正確なビルドは不明）。SKILL.md、source-generator、entrypoints、results を参照し、contracts と diagnostics を検索。再帰経路の型付き項目の範囲に迷い、GetChildren と型情報で項目を特定した。

[初稿](Program.cs) を修正せず [共通プロジェクト](../Quality313/first/First.csproj) とともに空の作業先へ置いた。資格情報を引き継がず、空のキャッシュと対象パッケージだけのローカル取得元で復元。Release ビルドの警告とエラーは 0。[実行ログ](results.txt) のとおり .NET 10・11 で子の数量の親、パンくずの順序、有限な葉からの列挙、保存後の復元、先頭の子だけの変更 2 → 4 と項目への逆引きが成功した。

採用判断は #328 と #329 に記録。開発時の確認であり、公開直前は最終候補で再検証する。
