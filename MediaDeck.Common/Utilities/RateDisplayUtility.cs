namespace MediaDeck.Common.Utilities;

/// <summary>
/// レート（評価）を画面表示用の文字列に変換するユーティリティ。
/// </summary>
public static class RateDisplayUtility {
	/// <summary>
	/// 未評価を表す表示文字列。
	/// </summary>
	public const string UnratedText = "—";

	/// <summary>
	/// レートが未評価（負の値）であるかどうかを判定します。
	/// </summary>
	/// <param name="rate">レート値。</param>
	/// <returns>未評価の場合は <see langword="true"/>。</returns>
	public static bool IsUnrated(int rate) {
		return rate < 0;
	}

	/// <summary>
	/// レートを表示用の文字列に変換します。未評価（負の値）の場合は <see cref="UnratedText"/> を返します。
	/// </summary>
	/// <param name="rate">レート値。</param>
	/// <returns>表示用の文字列。</returns>
	public static string ToDisplayText(int rate) {
		return IsUnrated(rate) ? UnratedText : rate.ToString(System.Globalization.CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// 評価コントロールのキャプション用文字列に変換します。
	/// 複数選択時の平均値にも対応するため小数第1位まで表示し、未評価（負の値）の場合は空文字列を返します。
	/// </summary>
	/// <param name="rate">レート値（複数選択時は平均値）。</param>
	/// <returns>キャプション用の文字列。</returns>
	public static string ToCaptionText(double rate) {
		return double.IsNaN(rate) || rate < 0 ? string.Empty : rate.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
	}
}