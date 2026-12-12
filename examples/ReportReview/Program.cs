using System.Globalization;
using StructuralInspection;

// 設定画面は送液ポンプの流量と送液量を同じグループに並べる。
// 旧版で保存した参照と期待値を利用側に固定し、新しい定義から作り直さない。
var id = new CatalogId("method");
var pump = new FieldReference(id, new("pump"));
var flow = new FieldReference(id, new("flow"));
var volume = new FieldReference(id, new("volume"));
var saved = new FieldSelectionSnapshot(1, [new(flow, []), new(volume, [])]);
var before = new Method(new Pump(2m, 5));
var after = new Method(new Pump(2m, 6));

// 元モデルで変わったのは運転時間。元の定義には計算列がない。
var original = Method.CreateFieldCatalog();
if (!original.TryGetField(new(id, new("flow")), out var declared) || declared.Parent != pump ||
    original.TryGetField(volume, out _) || before.CompareStructure(after).Changes.Single() is not Change.Modified)
    throw new InvalidOperationException("元の構造が変わりました。");

// 1. 帳票の構造を自分で定義できる場合。入力の全項目を列挙する必要はない。
int calculations = 0;
var catalog = FieldCatalog<Method>.Define(id, fields =>
    fields.Group(pump.FieldId, method => method.Pump, group =>
    {
        group.Field(flow.FieldId, p => p!.FlowRate);
        group.Field(volume.FieldId, p =>
        {
            calculations++;
            return p!.FlowRate * p.Minutes;
        }, culture => culture.TwoLetterISOLanguageName == "ja" ? "送液量" : "Volume");
    }));

// 2. 旧設定と単位を含む既知の入出力を、アプリ側の互換性テストで確認する。
var view = catalog.Restore(saved);
if (!catalog.TryGetField(volume, out var definition) || definition.Parent != pump ||
    definition.ValueType != typeof(decimal) || calculations != 0)
    throw new InvalidOperationException("旧設定と現在の列が一致しません。");
if (view.Read(new Method(Pump: null)).Any(v => v is not FieldValue.NullAncestor) || calculations != 0)
    throw new InvalidOperationException("ポンプがない入力で値を計算しました。");

var comparison = view.CompareStructure(before, after);
var change = comparison.Changes.Single();
if (change is not Change.Modified
    { Before: InspectionNode.Scalar { Value: 10m }, After: InspectionNode.Scalar { Value: 12m } })
    throw new InvalidOperationException("流量 2 mL/min で 5 分と 6 分の送液量が想定と異なります。");

// 3. 変更行をクリックして項目設定に戻る。この例に辞書や追加・削除はない。
var context = PresentationContext.ForCulture(CultureInfo.GetCultureInfo("ja-JP"));
var projected = comparison.Project();
var clicked = projected.EnumerateRows().Single(row => row.After?.DirectChange is Change.Modified).After!;
var html = projected.RenderHtml(context);
if (!html.Contains("12") || calculations != 2)
    throw new InvalidOperationException("投影や出力で計算を繰り返しました。");

// 同じカタログを使い、差分ログとクリックした表示行から同じ設定に戻る。
if (!catalog.TryGetField(change, out var logged) || logged.Reference != volume ||
    !catalog.TryGetField(clicked, out var field) || field.Reference != logged.Reference ||
    original.TryGetField(clicked, out _) || calculations != 2)
    throw new InvalidOperationException("再計算せずに元の項目を特定できません。");
Console.WriteLine($"{field.GetDisplayName(context)} → {field.Reference.CatalogId.Value}/{field.Reference.FieldId.Value}");

[GenerateInspection, GenerateFieldCatalog("method")]
public sealed partial record Method([property: FieldId("pump")] Pump? Pump);
public sealed record Pump([property: FieldId("flow")] decimal FlowRate, int Minutes);
