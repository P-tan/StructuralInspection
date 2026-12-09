# リソースとenumのローカライズ

| 属性 | 対象 | 意味と注意点 |
| --- | --- | --- |
| Display(Name="面積", Order=1) | プロパティ・フィールド、enum定数 | 名前・静的表示順。Nameは比較IDを変えない。Orderは出力順であり比較順ではない。 |
| PresentationResource(typeof(Labels), KeyPattern="{Type}_{Member}") | assembly / class / struct / interface / enum | 既定の表示リソース型・キー命名。型指定がassembly指定に優先。 |
| PresentationResourceKey("Custom", ResourceType=typeof(Labels)) | プロパティ・フィールド（enum定数含む） | 個別キーと任意のリソース型を指定。型省略時は既定リソース型が必要。Display.Name/ResourceTypeによる明示名と競合させない。 |

### リソースとenumのローカライズ

- 単純な固定名は Display(Name=...)。個別リソースなら Display(Name=nameof(Labels.SomeKey), ResourceType=typeof(Labels))。多数のメンバー・enumには型またはassemblyの PresentationResource を使い、例外のみ PresentationResourceKey で上書きする。型の既定 > assemblyの既定。明示名 > 既定命名。リソース型はアクセス可能で、キーに対応する public static string プロパティ（public getter）が必要。実際の翻訳は ResourceManager を使用する。
- 既定 KeyPattern は {Type}_{Member}。Type は宣言型名（ネスト型は "_" 連結、ジェネリックのarityを除く）、Member は元のメンバー名（InspectionIdではない）、Namespace は "." を "_" に変換した名前。自動キーの重複・未知のトークンは診断対象。
- Visual Studio等でneutral .resxからアクセス可能な強い型付きリソースクラスを生成し、カルチャ別 .ja.resx 等を追加する。neutralのキーと型のプロパティを同期する。外部リソースアセンブリも利用可能。Generatorにneutral .resxを AdditionalFiles として登録すると内容を追加検証できる（任意、同名の候補を複数登録しない）。翻訳欠落は親/neutralへフォールバック。表示のCultureとUICultureを分離する。
- enum定数のDisplay/PresentationResourceを値・キーの既定表示に利用できる。通常enumの別名や未定義値は新しいIdentityを作らない。[Flags] enumはビット単位の集合として検査される。値全体をScalarで比較したい場合はメンバーをInspectionAtomicで指定する。

次のリソース例は複数ファイル構成。Consoleプロジェクトの RootNamespace を SkillExamples に設定（csprojの PropertyGroupに RootNamespace=SkillExamples）、Program.csと2個の.resxをプロジェクトルートに配置する。実プロジェクトでは対応する生成済みリソースクラスを使用してよい。ここでは手書きの最小型で要件を明示する。

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Resources;
using StructuralInspection;

var snapshot = new LocalizedMethod(1.25, Mode.B, 7).Inspect();
var view = snapshot.Project()!;
var ja = new PresentationContext(CultureInfo.GetCultureInfo("fr-FR"), CultureInfo.GetCultureInfo("ja-JP"));
var en = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("en-US"));
var threshold = view.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Threshold" });
var mode = view.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Mode" });
var manual = view.Children.Single(x => x.Origin.Node.Segment is PathSegment.Member { Id: "Manual" });
if (threshold.GetDisplayName(ja) != "閾値" ||
    threshold.GetDisplayName(en) != "Threshold" ||
    threshold.GetDisplayValue(ja) != "1,25" ||
    mode.GetDisplayValue(ja) != "Mode B" ||
    manual.GetDisplayName(ja) != "手動" ||
    manual.GetDisplayName(en) != "Manual")
    throw new InvalidOperationException("Resource or culture contract failed.");

[GenerateInspection, PresentationResource(typeof(Labels))]
public sealed record LocalizedMethod(
    [property: DisplayFormat(DataFormatString = "{0:F2}")] double Threshold,
    Mode Mode,
    [property: PresentationResourceKey(nameof(Labels.ManualLabel))] int Manual);

[PresentationResource(typeof(Labels))]
public enum Mode { A, B }

public static class Labels
{
    public static ResourceManager ResourceManager { get; } = new("SkillExamples.Labels", typeof(Labels).Assembly);
    public static string LocalizedMethod_Threshold => ResourceManager.GetString(nameof(LocalizedMethod_Threshold), CultureInfo.CurrentUICulture)!;
    public static string LocalizedMethod_Mode => ResourceManager.GetString(nameof(LocalizedMethod_Mode), CultureInfo.CurrentUICulture)!;
    public static string ManualLabel => ResourceManager.GetString(nameof(ManualLabel), CultureInfo.CurrentUICulture)!;
    public static string Mode_A => ResourceManager.GetString(nameof(Mode_A), CultureInfo.CurrentUICulture)!;
    public static string Mode_B => ResourceManager.GetString(nameof(Mode_B), CultureInfo.CurrentUICulture)!;
}
```

### Labels.resx

```xml
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <data name="LocalizedMethod_Threshold"><value>Threshold</value></data>
  <data name="LocalizedMethod_Mode"><value>Mode</value></data>
  <data name="ManualLabel"><value>Manual</value></data>
  <data name="Mode_A"><value>Mode A</value></data>
  <data name="Mode_B"><value>Mode B</value></data>
</root>
```

### Labels.ja.resx

```xml
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <data name="LocalizedMethod_Threshold"><value>閾値</value></data>
  <data name="ManualLabel"><value>手動</value></data>
  <data name="Mode_A"><value>モードA</value></data>
</root>
```

この例では明示したCultureによる数値書式とUICultureによる名前解決、欠落したMode_Bのneutral fallbackを検証する。PresentationContextを変えるだけで再表示でき、比較のやり直しは不要。

