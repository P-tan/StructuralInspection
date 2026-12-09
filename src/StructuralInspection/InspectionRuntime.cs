using System.ComponentModel;
using System.Globalization;

namespace StructuralInspection;

[EditorBrowsable(EditorBrowsableState.Never)]
public static partial class InspectionRuntime
{
    public static string? FormatValue<TFormatter, T>(object? value, CultureInfo culture)
        where TFormatter : IPresentationFormatter<T>
        => value is null ? default(T) is null ? TFormatter.Format(default!, culture) : null
                         : TFormatter.Format((T)value, culture);

    // Scalar and key rendering uses the same per-bit labels as the set tree.
    // Zero is the only non-bit value for which an exact label is used.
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
