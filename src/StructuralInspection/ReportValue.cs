using System.Globalization;

namespace StructuralInspection;

/// <summary>基本値、代替文字列、測定不能、エラーのいずれかを保持する一つの帳票値です。</summary>
/// <typeparam name="T">書式設定の対象となる基本型。基本値に null を許すときは null 許容型を使います。</typeparam>
/// <remarks>モデルの宣言型に ReportValue&lt;T&gt; を使います。状態のコードは翻訳前の値で比較します。</remarks>
[InspectionAtomic]
public abstract record ReportValue<T> : IFormattable
{
    private ReportValue() { }

    /// <summary>基本値です。Data が null でもこの状態を維持します。</summary>
    /// <param name="Data">取得した基本値。</param>
    public sealed record Value(T Data) : ReportValue<T>
    {
        internal override string Display(CultureInfo culture) => DisplayFormatting.Format(Data, culture);
    }

    /// <summary>そのまま表示する代替文字列です。</summary>
    public sealed record Text : ReportValue<T>
    {
        /// <summary>代替文字列を指定します。</summary>
        public Text(string data) => Data = data ?? throw new ArgumentNullException(nameof(data));

        /// <summary>翻訳しない文字列です。</summary>
        public string Data { get; }

        internal override string Display(CultureInfo culture) => Data;
    }

    /// <summary>測定不能や対象外を表します。</summary>
    public sealed record Unavailable : ReportValue<T>
    {
        /// <summary>理由を示すコードを指定します。</summary>
        public Unavailable(string code)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            Code = code;
        }

        /// <summary>表示言語に依存しない理由コードです。</summary>
        public string Code { get; }

        internal override string Display(CultureInfo culture) => Code;
    }

    /// <summary>入力に明示されたエラーです。Getter の例外を自動変換しません。</summary>
    public sealed record Error : ReportValue<T>
    {
        /// <summary>エラーコードと任意の詳細を指定します。</summary>
        public Error(string code, string? detail = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            Code = code;
            Detail = detail;
        }

        /// <summary>表示言語に依存しないエラーコードです。</summary>
        public string Code { get; }

        /// <summary>比較対象の詳細です。既定の表示ではコードだけを出力します。</summary>
        public string? Detail { get; }

        internal override string Display(CultureInfo culture) => Code;
    }

    /// <summary>現在のカルチャで基本値、代替文字列、または状態コードを表示します。</summary>
    public sealed override string ToString() => Display(CultureInfo.CurrentCulture);

    string IFormattable.ToString(string? format, IFormatProvider? provider)
        => format is not null && this is Value { Data: IFormattable data }
            ? data.ToString(format, provider)
            : Display(provider as CultureInfo ?? CultureInfo.CurrentCulture);

    // A record's protected copy constructor remains accessible to derived records.
    // Only this assembly can implement the display contract for a concrete state.
    internal abstract string Display(CultureInfo culture);
}
