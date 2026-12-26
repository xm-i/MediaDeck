using System.Text;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// .NET の短い日付の書式を、WinUI の日付のコントロールが受け取る書式に変換するユーティリティ。
/// </summary>
/// <remarks>
/// <c>CalendarDatePicker.DateFormat</c> などは、.NET のカルチャではなく Windows の
/// <c>DateTimeFormatter</c> の書式（<c>{year.full}/{month.integer(2)}/{day.integer(2)}</c> など）で指定する。
/// </remarks>
public static class WindowsDateFormat {
	/// <summary>
	/// 地域設定の短い日付を表す書式。変換できない書式のときに使う
	/// </summary>
	public const string RegionalShortDate = "shortdate";

	/// <summary>
	/// .NET の短い日付の書式を、<c>DateTimeFormatter</c> の書式に変換します。
	/// </summary>
	/// <param name="shortDatePattern">.NET の短い日付の書式（<c>yyyy/MM/dd</c> など）。</param>
	/// <returns>
	/// 変換した書式。年・月・日の数字と区切り以外（曜日・元号・引用符で囲んだ文字など）を含む場合は <see cref="RegionalShortDate"/>。
	/// </returns>
	public static string FromShortDatePattern(string shortDatePattern) {
		ArgumentNullException.ThrowIfNull(shortDatePattern);
		var result = new StringBuilder();
		var index = 0;
		while (index < shortDatePattern.Length) {
			var symbol = shortDatePattern[index];
			var length = shortDatePattern.AsSpan(index).IndexOfAnyExcept(symbol) is var end and >= 0 ? end : shortDatePattern.Length - index;
			if (ConvertPart(symbol, length) is not { } part) {
				return RegionalShortDate;
			}
			result.Append(part);
			index += length;
		}
		return result.Length > 0 ? result.ToString() : RegionalShortDate;
	}

	/// <summary>
	/// 書式のうち、同じ文字が続く 1 か所を変換します。
	/// </summary>
	/// <param name="symbol">書式の文字。</param>
	/// <param name="length">続いている数。</param>
	/// <returns>変換した書式。対応していない場合は <see langword="null"/>。</returns>
	private static string? ConvertPart(char symbol, int length) {
		return (symbol, length) switch {
			('y', 4) => "{year.full}",
			('y', 2) => "{year.abbreviated(2)}",
			('M', 1) => "{month.integer}",
			('M', 2) => "{month.integer(2)}",
			('d', 1) => "{day.integer}",
			('d', 2) => "{day.integer(2)}",
			('/' or '-' or '.' or ',' or ' ', _) => new string(symbol, length),
			_ => null,
		};
	}
}