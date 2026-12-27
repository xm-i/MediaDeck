using System.Globalization;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 「400MB」「1.5 GB」のような単位付きのファイルサイズ表記を扱うユーティリティ。
/// </summary>
/// <remarks>
/// 単位は 1024 倍ごととする。表示の単位は UI の言語に合わせ（フランス語は <c>Ko</c> / <c>Mo</c>、ロシア語は <c>КБ</c> / <c>МБ</c>）、
/// 入力ではどの言語の単位も受け付ける。
/// </remarks>
public static class FileSizeText {
	/// <summary>表示に使う既定の単位（バイト、KB、MB、GB、TB の順）。</summary>
	private static readonly string[] DefaultDisplayUnits = ["B", "KB", "MB", "GB", "TB"];

	/// <summary>フランス語の表示の単位（octet を使う）。</summary>
	private static readonly string[] FrenchDisplayUnits = ["o", "Ko", "Mo", "Go", "To"];

	/// <summary>ロシア語の表示の単位。</summary>
	private static readonly string[] RussianDisplayUnits = ["Б", "КБ", "МБ", "ГБ", "ТБ"];

	/// <summary>単位とバイト数の倍率。長い表記から順に照合する。</summary>
	private static readonly (string Unit, double Multiplier)[] Units = [
		("KIB", 1024d),
		("MIB", 1024d * 1024),
		("GIB", 1024d * 1024 * 1024),
		("TIB", 1024d * 1024 * 1024 * 1024),
		("KB", 1024d),
		("MB", 1024d * 1024),
		("GB", 1024d * 1024 * 1024),
		("TB", 1024d * 1024 * 1024 * 1024),
		("KO", 1024d),
		("MO", 1024d * 1024),
		("GO", 1024d * 1024 * 1024),
		("TO", 1024d * 1024 * 1024 * 1024),
		("КБ", 1024d),
		("МБ", 1024d * 1024),
		("ГБ", 1024d * 1024 * 1024),
		("ТБ", 1024d * 1024 * 1024 * 1024),
		("K", 1024d),
		("M", 1024d * 1024),
		("G", 1024d * 1024 * 1024),
		("T", 1024d * 1024 * 1024 * 1024),
		("B", 1d),
		("O", 1d),
		("Б", 1d),
	];

	/// <summary>
	/// バイト数を、現在の UI の言語の単位と現在のカルチャの数値書式で表示用の文字列にします（例: <c>1.50 MB</c>、<c>1,50 Mo</c>）。
	/// </summary>
	/// <param name="bytes">バイト数。</param>
	/// <returns>表示用の文字列。</returns>
	public static string Format(long bytes) {
		return Format(bytes, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// バイト数を、指定した UI の言語の単位と数値書式で表示用の文字列にします。
	/// </summary>
	/// <param name="bytes">バイト数。</param>
	/// <param name="uiCulture">単位の言語を決めるカルチャ。</param>
	/// <param name="formatProvider">数値の書式（小数点の記号）に使う書式プロバイダー。</param>
	/// <returns>表示用の文字列。単位が付かないバイト数は小数点を表示しない。</returns>
	public static string Format(long bytes, CultureInfo uiCulture, IFormatProvider? formatProvider) {
		var units = GetDisplayUnits(uiCulture);
		var size = (double)bytes;
		var index = 0;
		while (index < units.Length - 1 && Math.Abs(size) >= 1024) {
			size /= 1024;
			index++;
		}
		var number = index == 0
			? size.ToString("0", formatProvider)
			: size.ToString("0.00", formatProvider);
		return $"{number} {units[index]}";
	}

	/// <summary>
	/// UI の言語に対応する表示の単位を取得します。
	/// </summary>
	/// <param name="uiCulture">UI のカルチャ。</param>
	/// <returns>バイト、KB、MB、GB、TB の順の単位。</returns>
	private static string[] GetDisplayUnits(CultureInfo uiCulture) {
		return uiCulture.TwoLetterISOLanguageName switch {
			"fr" => FrenchDisplayUnits,
			"ru" => RussianDisplayUnits,
			_ => DefaultDisplayUnits,
		};
	}

	/// <summary>
	/// 単位付きのファイルサイズ表記をバイト数に変換します。単位が無い場合はバイトとみなします。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>400MB</c>、<c>1.5 GB</c>、<c>512k</c>、<c>2048</c>）。</param>
	/// <param name="bytes">変換後のバイト数。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	/// <remarks>小数点・桁区切りは現在のカルチャ（Windows の地域設定）を手がかりに判定する。</remarks>
	public static bool TryParse(string? text, out long bytes) {
		return TryParse(text, CultureInfo.CurrentCulture, out bytes);
	}

	/// <summary>
	/// 単位付きのファイルサイズ表記を、指定した書式プロバイダーの小数点記号を手がかりにバイト数へ変換します。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>400MB</c>、<c>1.5 GB</c>、<c>1,5 GB</c>、<c>2048</c>）。</param>
	/// <param name="provider">小数点記号の判定に使う書式プロバイダー。カンマを小数点に使う地域でも <c>1,5 GB</c> を 1.5 GB と読むために使う。</param>
	/// <param name="bytes">変換後のバイト数。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	/// <remarks>判定規則は <see cref="DecimalSeparatorNormalizer"/> を参照。</remarks>
	public static bool TryParse(string? text, IFormatProvider? provider, out long bytes) {
		return TryParse(text, provider, out bytes, out _);
	}

	/// <summary>
	/// ファイルサイズ表記と同じ値に見えるバイト数の範囲を求めます。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>1.5 GB</c>）。</param>
	/// <param name="minBytes">範囲の下限（この値を含む）。</param>
	/// <param name="maxBytes">範囲の上限（この値を含む）。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	/// <remarks>
	/// <see cref="Format(long)"/> は KB 以上を小数 2 桁へ丸めるため、画面で「1.50 GB」と表示されるファイルの実際のサイズには幅がある。
	/// 単位が付かないバイト数は丸めないため、範囲の両端が同じになる。
	/// </remarks>
	public static bool TryParseDisplayedRange(string? text, out long minBytes, out long maxBytes) {
		if (!TryParse(text, CultureInfo.CurrentCulture, out var bytes, out var multiplier)) {
			minBytes = 0;
			maxBytes = 0;
			return false;
		}
		var tolerance = (long)(multiplier * 0.005);
		minBytes = Math.Max(0, bytes - tolerance);
		maxBytes = bytes > long.MaxValue - tolerance ? long.MaxValue : bytes + tolerance;
		return true;
	}

	/// <summary>
	/// 単位付きのファイルサイズ表記を、バイト数と、付いていた単位の倍率に変換します。
	/// </summary>
	/// <param name="text">入力文字列。</param>
	/// <param name="provider">小数点記号の判定に使う書式プロバイダー。</param>
	/// <param name="bytes">変換後のバイト数。</param>
	/// <param name="multiplier">単位の倍率。単位が無い場合は 1。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	private static bool TryParse(string? text, IFormatProvider? provider, out long bytes, out double multiplier) {
		bytes = 0;
		multiplier = 1d;
		if (string.IsNullOrWhiteSpace(text)) {
			return false;
		}
		var trimmed = DecimalSeparatorNormalizer.Normalize(text.Trim(), provider);
		foreach (var (unit, value) in Units) {
			if (trimmed.EndsWith(unit, StringComparison.OrdinalIgnoreCase)) {
				multiplier = value;
				trimmed = trimmed[..^unit.Length].TrimEnd();
				break;
			}
		}
		if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
			|| number < 0
			|| double.IsInfinity(number * multiplier)
			|| number * multiplier > long.MaxValue) {
			return false;
		}
		bytes = (long)Math.Round(number * multiplier);
		return true;
	}
}