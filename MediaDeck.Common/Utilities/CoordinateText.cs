using System.Globalization;
using System.Text;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 緯度・経度（度）の入力文字列を数値に変換するユーティリティ。
/// </summary>
public static class CoordinateText {
	/// <summary>
	/// 緯度の絶対値の上限（度）
	/// </summary>
	public const double MaxLatitude = 90d;

	/// <summary>
	/// 経度の絶対値の上限（度）
	/// </summary>
	public const double MaxLongitude = 180d;

	/// <summary>
	/// 緯度の入力文字列を、現在のカルチャの小数点記号を手がかりに数値へ変換します。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>35.681236</c>、<c>-33,8688</c>、<c>35.5°</c>）。</param>
	/// <param name="latitude">変換後の緯度（-90 〜 90）。</param>
	/// <returns>変換でき、範囲内の場合は <see langword="true"/>。</returns>
	public static bool TryParseLatitude(string? text, out double latitude) {
		return TryParseDegrees(text, MaxLatitude, CultureInfo.CurrentCulture, out latitude);
	}

	/// <summary>
	/// 経度の入力文字列を、現在のカルチャの小数点記号を手がかりに数値へ変換します。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>139.767125</c>、<c>-0,1276</c>）。</param>
	/// <param name="longitude">変換後の経度（-180 〜 180）。</param>
	/// <returns>変換でき、範囲内の場合は <see langword="true"/>。</returns>
	public static bool TryParseLongitude(string? text, out double longitude) {
		return TryParseDegrees(text, MaxLongitude, CultureInfo.CurrentCulture, out longitude);
	}

	/// <summary>
	/// 緯度・経度の入力文字列を数値へ変換し、絶対値が上限以内かを確かめます。
	/// </summary>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>全角の数字・記号、マイナス記号（<c>−</c>）、末尾の度記号（<c>°</c>）を受け付ける。</description></item>
	/// <item><description>区切り記号（<c>.</c> または <c>,</c>）が 1 つだけの場合は、後ろの桁数にかかわらず小数点とみなす
	/// （緯度・経度は 180 以下なので、<c>35,681</c> を桁区切りと読む必要がないため）。</description></item>
	/// <item><description>それ以外は <see cref="DecimalSeparatorNormalizer"/> の規則で小数点・桁区切りを判定する。</description></item>
	/// </list>
	/// </remarks>
	/// <param name="text">入力文字列。</param>
	/// <param name="limit">絶対値の上限（度）。</param>
	/// <param name="provider">小数点記号の判定に使う書式プロバイダー。</param>
	/// <param name="degrees">変換後の値（度）。</param>
	/// <returns>変換でき、範囲内の場合は <see langword="true"/>。</returns>
	public static bool TryParseDegrees(string? text, double limit, IFormatProvider? provider, out double degrees) {
		degrees = 0d;
		if (string.IsNullOrWhiteSpace(text)) {
			return false;
		}

		var normalized = text.Normalize(NormalizationForm.FormKC).Trim()
			.Replace('\u2212', '-')
			.TrimEnd('°')
			.TrimEnd();
		var separatorCount = normalized.Count(c => c is '.' or ',');
		normalized = separatorCount == 1
			? normalized.Replace(',', '.')
			: DecimalSeparatorNormalizer.Normalize(normalized, provider);

		const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
		if (!double.TryParse(normalized, styles, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value) || Math.Abs(value) > limit) {
			return false;
		}
		degrees = value;
		return true;
	}
}