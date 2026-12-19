using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 文字列中の数値の小数点・桁区切りを、インバリアント形式（小数点は <c>.</c>、桁区切りなし）にそろえるユーティリティ。
/// </summary>
/// <remarks>
/// ドイツ語圏などカンマを小数点に使う地域では、ユーザー入力（<c>1,5 GB</c>）や、地域設定に従って書式化されたメタデータ
/// （<c>f/2,8</c>、<c>29,97 fps</c>）にカンマの小数点が含まれる。数値ごとに次の規則で判定する。
/// <list type="bullet">
/// <item><description><c>.</c> と <c>,</c> の両方を含む場合は、後ろにある方を小数点、もう一方を桁区切りとみなす（<c>1.234,5</c> / <c>1,234.5</c>）。</description></item>
/// <item><description>同じ記号が複数ある場合は、すべての後ろが 3 桁であれば桁区切りとみなす（<c>1,234,567</c> / <c>1.234.567</c>）。</description></item>
/// <item><description>記号が 1 つで後ろが 3 桁以外なら小数点とみなす（<c>1,5</c> / <c>29,97</c>）。</description></item>
/// <item><description>記号が 1 つで後ろがちょうど 3 桁（<c>1,500</c> / <c>1.500</c>）は区別できないため、指定した小数点記号と同じなら小数点、異なれば桁区切りとみなす。</description></item>
/// </list>
/// 規則に当てはまらない数値は変更しない（呼び出し側の解析で失敗させる）。
/// </remarks>
public static partial class DecimalSeparatorNormalizer {
	[GeneratedRegex(@"\d[\d.,]*\d|\d", RegexOptions.CultureInvariant)]
	private static partial Regex NumberRunRegex();

	/// <summary>
	/// 書式プロバイダーの小数点記号を判定の手がかりにして、文字列中の数値をインバリアント形式にそろえます。
	/// </summary>
	/// <param name="text">対象の文字列。</param>
	/// <param name="provider">判定に使う書式プロバイダー。<c>null</c> の場合は現在のカルチャ。</param>
	/// <returns>数値の小数点・桁区切りをそろえた文字列。</returns>
	public static string Normalize(string text, IFormatProvider? provider) {
		var separator = NumberFormatInfo.GetInstance(provider ?? CultureInfo.CurrentCulture).NumberDecimalSeparator;
		return Normalize(text, separator == "," ? ',' : '.');
	}

	/// <summary>
	/// 曖昧な場合の小数点記号を指定して、文字列中の数値をインバリアント形式にそろえます。
	/// </summary>
	/// <param name="text">対象の文字列。</param>
	/// <param name="preferredDecimalSeparator"><c>1,500</c> のように区別できない場合に小数点とみなす記号（<c>.</c> または <c>,</c>）。</param>
	/// <returns>数値の小数点・桁区切りをそろえた文字列。</returns>
	public static string Normalize(string text, char preferredDecimalSeparator) {
		if (string.IsNullOrEmpty(text) || (text.IndexOf(',') < 0 && text.IndexOf('.') < 0)) {
			return text;
		}
		return NumberRunRegex().Replace(text, match => NormalizeNumber(match.Value, preferredDecimalSeparator));
	}

	/// <summary>
	/// 数字と区切り記号だけからなる 1 つの数値をインバリアント形式にそろえます。
	/// </summary>
	/// <param name="number">数字と <c>.</c> / <c>,</c> からなる数値文字列。</param>
	/// <param name="preferredDecimalSeparator">区別できない場合に小数点とみなす記号。</param>
	/// <returns>そろえた数値文字列。規則に当てはまらない場合は元の文字列。</returns>
	private static string NormalizeNumber(string number, char preferredDecimalSeparator) {
		var commaCount = number.Count(x => x == ',');
		var dotCount = number.Count(x => x == '.');
		if (commaCount == 0 && dotCount == 0) {
			return number;
		}

		if (commaCount > 0 && dotCount > 0) {
			var decimalSeparator = number.LastIndexOf(',') > number.LastIndexOf('.') ? ',' : '.';
			var groupSeparator = decimalSeparator == ',' ? '.' : ',';
			var decimalIndex = number.LastIndexOf(decimalSeparator);
			if (number.Count(x => x == decimalSeparator) != 1 || !HasValidGroups(number[..decimalIndex], groupSeparator)) {
				return number;
			}
			return Rebuild(number, groupSeparator, decimalSeparator);
		}

		var separator = commaCount > 0 ? ',' : '.';
		var count = Math.Max(commaCount, dotCount);
		if (count > 1) {
			// 同じ記号が複数ある場合は桁区切りとしてだけ解釈できる
			return HasValidGroups(number, separator) ? number.Replace(separator.ToString(), string.Empty, StringComparison.Ordinal) : number;
		}

		var digitsAfter = number.Length - number.IndexOf(separator) - 1;
		var isDecimal = digitsAfter != 3 || separator == preferredDecimalSeparator;
		return isDecimal
			? number.Replace(separator, '.')
			: number.Replace(separator.ToString(), string.Empty, StringComparison.Ordinal);
	}

	/// <summary>
	/// 桁区切りの位置が正しい（先頭が 1〜3 桁で、以降が 3 桁ずつ）かを判定します。
	/// </summary>
	/// <param name="integerPart">整数部の文字列。</param>
	/// <param name="groupSeparator">桁区切り記号。</param>
	/// <returns>正しければ <c>true</c>。</returns>
	private static bool HasValidGroups(string integerPart, char groupSeparator) {
		var groups = integerPart.Split(groupSeparator);
		if (groups.Length == 1) {
			return true;
		}
		return groups[0].Length is >= 1 and <= 3 && groups.Skip(1).All(x => x.Length == 3);
	}

	/// <summary>
	/// 桁区切りを取り除き、小数点を <c>.</c> に置き換えた文字列を作ります。
	/// </summary>
	/// <param name="number">数値文字列。</param>
	/// <param name="groupSeparator">桁区切り記号。</param>
	/// <param name="decimalSeparator">小数点記号。</param>
	/// <returns>インバリアント形式の数値文字列。</returns>
	private static string Rebuild(string number, char groupSeparator, char decimalSeparator) {
		var builder = new StringBuilder(number.Length);
		foreach (var c in number) {
			if (c == groupSeparator) {
				continue;
			}
			builder.Append(c == decimalSeparator ? '.' : c);
		}
		return builder.ToString();
	}
}