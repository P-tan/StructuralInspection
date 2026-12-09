using System.ComponentModel;
using System.Globalization;

namespace StructuralInspection;

/// <summary>生成コード専用のランタイム補助操作。直接利用は想定しません。</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class InspectionRuntime
{
    /// <summary>生成専用。型付きFormatterを呼び出します。</summary>
    /// <typeparam name="TFormatter">表示書式の実装型。</typeparam>
    /// <typeparam name="T">対象の宣言型。</typeparam>
    /// <param name="value">元の値。</param>
    /// <param name="culture">書式カルチャ。</param>
    public static string? FormatValue<TFormatter, T>(object? value, CultureInfo culture)
        where TFormatter : IPresentationFormatter<T>
        => value is null ? default(T) is null ? TFormatter.Format(default!, culture) : null
                         : TFormatter.Format((T)value, culture);

    // Scalar and key rendering uses the same per-bit labels as the set tree.
    // Zero is the only non-bit value for which an exact label is used.
    /// <summary>生成専用。Flags enumの既定の表示を構成します。</summary>
    /// <typeparam name="T">enum型。</typeparam>
    /// <param name="value">元の値。</param>
    /// <param name="bits">幅を正規化したビット列。</param>
    /// <param name="fromBits">ビットからenumへの変換。</param>
    /// <param name="exact">個別の表示名関数。</param>
    /// <param name="culture">表示カルチャ。</param>
    public static string FormatFlags<T>(T value, ulong bits, Func<ulong, T> fromBits,
        Func<object?, CultureInfo, string?>? exact, CultureInfo culture) where T : struct, Enum
    {
        if (bits == 0 || (bits & (bits - 1)) == 0)
            return exact?.Invoke(value, culture) ?? value.ToString();

        var labels = new List<string>();
        while (bits != 0)
        {
            var flag = fromBits(TakeLowestBit(ref bits));
            labels.Add(exact?.Invoke(flag, culture) ?? flag.ToString());
        }
        return string.Join(culture.TextInfo.ListSeparator + " ", labels);
    }

}
