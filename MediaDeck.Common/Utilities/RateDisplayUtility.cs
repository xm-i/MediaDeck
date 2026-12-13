using System.Globalization;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 評価（レート）を画面表示用の文字列に変換するユーティリティ。
/// </summary>
public static class RateDisplayUtility {
	/// <summary>
	/// 未評価を表す表示文字列
	/// </summary>
	public const string UnratedText = "—";

	/// <summary>
	/// 評価の最大値
	/// </summary>
	public const int MaxRate = 5;

	/// <summary>
	/// 評価が未評価かどうかを判定します（未評価は -1 で保存され、評価は 1 以上）。
	/// </summary>
	/// <param name="rate">評価値</param>
	/// <returns>未評価の場合は <see langword="true"/></returns>
	public static bool IsUnrated(int rate) {
		return rate < 1;
	}

	/// <summary>
	/// 評価を星の文字列（例: ★★★）に変換します。未評価の場合は <see cref="UnratedText"/> を返します。
	/// </summary>
	/// <param name="rate">評価値</param>
	/// <returns>表示用の文字列</returns>
	public static string ToStarsText(int rate) {
		return IsUnrated(rate) ? UnratedText : new string('★', Math.Min(rate, MaxRate));
	}

	/// <summary>
	/// 評価コントロールのキャプション用の文字列に変換します。
	/// 複数選択時の平均値にも対応するため小数第 1 位まで表示し、未評価の場合は空文字列を返します。
	/// </summary>
	/// <param name="rate">評価値（複数選択時は平均値）</param>
	/// <returns>キャプション用の文字列</returns>
	public static string ToCaptionText(double rate) {
		return double.IsNaN(rate) || rate < 1 ? string.Empty : rate.ToString("0.#", CultureInfo.CurrentCulture);
	}
}