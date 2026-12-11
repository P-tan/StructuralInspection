using System.Globalization;

namespace StructuralInspection;

// Stable semantic resource keys, not physical resource names. Internal
// until the renderer configuration surface has been reviewed.
internal enum RenderLabel
{
    Item,Value,Before,After,Change,Added,Removed,Modified,Reordered,Unchanged,
    Root,Group,EmptyGroup,Null,EmptyString,Missing,Hidden,NotProjected,Collapsed,
    DisplayCollision,NoChanges,NoVisibleRows
}

internal sealed class RenderLabelSet
{
    private readonly Dictionary<RenderLabel,string> labels;
    private RenderLabelSet(Dictionary<RenderLabel,string> labels)=>this.labels=labels;

    internal string this[RenderLabel label]=>labels[label];

    internal static RenderLabelSet FromCulture(CultureInfo uiCulture,
        Func<string,CultureInfo,string?>? resolve=null)
    {
        ArgumentNullException.ThrowIfNull(uiCulture);
        var culture=CultureInfo.ReadOnly(uiCulture);
        bool japanese=false;
        for(var current=culture;current.Name.Length!=0;current=current.Parent)
            if(current.Name=="ja"){japanese=true;break;}
        var result=new Dictionary<RenderLabel,string>();
        foreach(var label in Enum.GetValues<RenderLabel>())
        {
            var text=resolve?.Invoke("RenderLabels."+label,culture)??Default(label,japanese);
            if(string.IsNullOrWhiteSpace(text))throw new ArgumentException("Required render label is empty: "+label,nameof(resolve));
            result.Add(label,text);
        }
        return new(result);
    }

    private static string Default(RenderLabel label,bool ja)=>label switch
    {
        RenderLabel.Item=>ja?"項目":"Item",
        RenderLabel.Value=>ja?"値":"Value",
        RenderLabel.Before=>ja?"変更前":"Before",
        RenderLabel.After=>ja?"変更後":"After",
        RenderLabel.Change=>ja?"差分":"Change",
        RenderLabel.Added=>ja?"追加":"Added",
        RenderLabel.Removed=>ja?"削除":"Removed",
        RenderLabel.Modified=>ja?"変更":"Modified",
        RenderLabel.Reordered=>ja?"順序変更":"Reordered",
        RenderLabel.Unchanged=>ja?"変更なし":"Unchanged",
        RenderLabel.Root=>ja?"ルート":"Root",
        RenderLabel.Group=>ja?"グループ":"Group",
        RenderLabel.EmptyGroup=>ja?"空グループ":"Empty group",
        RenderLabel.Null=>ja?"null":"Null",
        RenderLabel.EmptyString=>ja?"空文字列":"Empty string",
        RenderLabel.Missing=>ja?"欠損":"Missing",
        RenderLabel.Hidden=>ja?"非表示":"Hidden",
        RenderLabel.NotProjected=>ja?"未投影":"Not projected",
        RenderLabel.Collapsed=>ja?"省略":"collapsed",
        RenderLabel.DisplayCollision=>ja?"表示値一致":"same display",
        RenderLabel.NoChanges=>ja?"変更はありません。":"No changes.",
        RenderLabel.NoVisibleRows=>ja?"表示可能な行はありません。":"No visible rows.",
        _=>throw new ArgumentOutOfRangeException(nameof(label))
    };
}
