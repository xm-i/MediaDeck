using System.Globalization;
using System.Text.RegularExpressions;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 「600」「10:00」「1h30m」のような再生時間表記のパースとフォーマットを行うユーティリティ。
/// </summary>
/// <remarks>
/// 入力では、カンマの小数点（<c>1,5 min</c>）と、対応言語の単位（<c>1分30秒</c>、<c>1 Std. 30 Min.</c>、<c>2 ч 5 мин</c> など）も受け付ける。
/// </remarks>
public static partial class DurationText {
	private enum UnitCategory {
		Hour,
		Minute,
		Second,
	}

	private static readonly Dictionary<string, (UnitCategory Category, double Multiplier)> UnitMap = new(StringComparer.OrdinalIgnoreCase) {
		["h"] = (UnitCategory.Hour, 3600d),
		["hr"] = (UnitCategory.Hour, 3600d),
		["hrs"] = (UnitCategory.Hour, 3600d),
		["hour"] = (UnitCategory.Hour, 3600d),
		["hours"] = (UnitCategory.Hour, 3600d),
		["m"] = (UnitCategory.Minute, 60d),
		["min"] = (UnitCategory.Minute, 60d),
		["mins"] = (UnitCategory.Minute, 60d),
		["minute"] = (UnitCategory.Minute, 60d),
		["minutes"] = (UnitCategory.Minute, 60d),
		["s"] = (UnitCategory.Second, 1d),
		["sec"] = (UnitCategory.Second, 1d),
		["secs"] = (UnitCategory.Second, 1d),
		["second"] = (UnitCategory.Second, 1d),
		["seconds"] = (UnitCategory.Second, 1d),
		// 日本語・中国語・韓国語
		["時間"] = (UnitCategory.Hour, 3600d),
		["時"] = (UnitCategory.Hour, 3600d),
		["小时"] = (UnitCategory.Hour, 3600d),
		["小時"] = (UnitCategory.Hour, 3600d),
		["分"] = (UnitCategory.Minute, 60d),
		["分钟"] = (UnitCategory.Minute, 60d),
		["分鐘"] = (UnitCategory.Minute, 60d),
		["秒"] = (UnitCategory.Second, 1d),
		["秒钟"] = (UnitCategory.Second, 1d),
		["秒鐘"] = (UnitCategory.Second, 1d),
		["시간"] = (UnitCategory.Hour, 3600d),
		["분"] = (UnitCategory.Minute, 60d),
		["초"] = (UnitCategory.Second, 1d),
		// ドイツ語
		["std"] = (UnitCategory.Hour, 3600d),
		["stunde"] = (UnitCategory.Hour, 3600d),
		["stunden"] = (UnitCategory.Hour, 3600d),
		["minuten"] = (UnitCategory.Minute, 60d),
		["sek"] = (UnitCategory.Second, 1d),
		["sekunde"] = (UnitCategory.Second, 1d),
		["sekunden"] = (UnitCategory.Second, 1d),
		// スペイン語・ポルトガル語・イタリア語・フランス語
		["hora"] = (UnitCategory.Hour, 3600d),
		["horas"] = (UnitCategory.Hour, 3600d),
		["ora"] = (UnitCategory.Hour, 3600d),
		["ore"] = (UnitCategory.Hour, 3600d),
		["heure"] = (UnitCategory.Hour, 3600d),
		["heures"] = (UnitCategory.Hour, 3600d),
		["mn"] = (UnitCategory.Minute, 60d),
		["minuto"] = (UnitCategory.Minute, 60d),
		["minutos"] = (UnitCategory.Minute, 60d),
		["minuti"] = (UnitCategory.Minute, 60d),
		["seg"] = (UnitCategory.Second, 1d),
		["segundo"] = (UnitCategory.Second, 1d),
		["segundos"] = (UnitCategory.Second, 1d),
		["secondo"] = (UnitCategory.Second, 1d),
		["secondi"] = (UnitCategory.Second, 1d),
		["seconde"] = (UnitCategory.Second, 1d),
		["secondes"] = (UnitCategory.Second, 1d),
		// ロシア語
		["ч"] = (UnitCategory.Hour, 3600d),
		["час"] = (UnitCategory.Hour, 3600d),
		["часа"] = (UnitCategory.Hour, 3600d),
		["часов"] = (UnitCategory.Hour, 3600d),
		["мин"] = (UnitCategory.Minute, 60d),
		["минута"] = (UnitCategory.Minute, 60d),
		["минуты"] = (UnitCategory.Minute, 60d),
		["минут"] = (UnitCategory.Minute, 60d),
		["с"] = (UnitCategory.Second, 1d),
		["сек"] = (UnitCategory.Second, 1d),
		["секунда"] = (UnitCategory.Second, 1d),
		["секунды"] = (UnitCategory.Second, 1d),
		["секунд"] = (UnitCategory.Second, 1d),
	};

	/// <summary>
	/// 単位付きの数値を 1 つずつ読み取る正規表現。単位の直後の省略記号（<c>Std.</c>、<c>мин.</c> など）は読み飛ばす。
	/// </summary>
	/// <returns>正規表現。</returns>
	[GeneratedRegex(@"\G\s*(?<num>(?:\d+(?:\.\d+)?|\.\d+))\s*(?<unit>\p{L}+)(?:\.(?!\d))?", RegexOptions.CultureInvariant)]
	private static partial Regex UnitTokenRegex();

	/// <summary>
	/// 再生時間表記を秒数に変換します。単位が無い数値のみの場合は秒とみなします。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>600</c>、<c>10:00</c>、<c>1:30:00</c>、<c>10m</c>、<c>1h30m</c>、<c>1,5 min</c>、<c>1分30秒</c>）。</param>
	/// <param name="seconds">変換後の秒数。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	/// <remarks>小数点・桁区切りは現在のカルチャ（Windows の地域設定）を手がかりに判定する。</remarks>
	public static bool TryParse(string? text, out double seconds) {
		return TryParse(text, CultureInfo.CurrentCulture, out seconds);
	}

	/// <summary>
	/// 再生時間表記を、指定した書式プロバイダーの小数点記号を手がかりに秒数へ変換します。単位が無い数値のみの場合は秒とみなします。
	/// </summary>
	/// <param name="text">入力文字列。</param>
	/// <param name="provider">小数点記号の判定に使う書式プロバイダー。判定規則は <see cref="DecimalSeparatorNormalizer"/> を参照。</param>
	/// <param name="seconds">変換後の秒数。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	public static bool TryParse(string? text, IFormatProvider? provider, out double seconds) {
		seconds = 0d;
		if (string.IsNullOrWhiteSpace(text)) {
			return false;
		}

		var trimmed = DecimalSeparatorNormalizer.Normalize(text.Trim(), provider);

		if (trimmed.Contains(':', StringComparison.Ordinal)) {
			return TryParseColonFormat(trimmed, out seconds);
		}

		if (double.TryParse(trimmed, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var numericSeconds)) {
			if (double.IsNaN(numericSeconds) || double.IsInfinity(numericSeconds) || numericSeconds < 0d) {
				return false;
			}
			seconds = numericSeconds;
			return true;
		}

		return TryParseUnitFormat(trimmed, out seconds);
	}

	/// <summary>
	/// 秒数を <c>m:ss</c> または <c>h:mm:ss</c> 形式（小数秒ありの場合は末尾付与）にフォーマットします。
	/// </summary>
	/// <param name="seconds">秒数。</param>
	/// <returns>フォーマットされた再生時間文字列。</returns>
	public static string Format(double seconds) {
		if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0d) {
			return "0:00";
		}

		var totalMillis = (long)Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero);
		var totalSeconds = totalMillis / 1000;
		var millis = totalMillis % 1000;

		var hours = totalSeconds / 3600;
		var minutes = totalSeconds % 3600 / 60;
		var secs = totalSeconds % 60;

		var baseText = hours > 0
			? $"{hours}:{minutes:D2}:{secs:D2}"
			: $"{minutes}:{secs:D2}";

		if (millis == 0) {
			return baseText;
		}

		var fraction = millis.ToString("D3", CultureInfo.InvariantCulture).TrimEnd('0');
		return $"{baseText}.{fraction}";
	}

	private static bool TryParseColonFormat(string text, out double seconds) {
		seconds = 0d;
		var parts = text.Split(':');
		if (parts.Length is < 2 or > 3) {
			return false;
		}

		foreach (var part in parts) {
			if (string.IsNullOrEmpty(part) || part.Any(char.IsWhiteSpace)) {
				return false;
			}
		}

		if (parts.Length == 2) {
			if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)) {
				return false;
			}
			if (!TryParseSecondSegment(parts[1], out var secs)) {
				return false;
			}
			var total = (minutes * 60d) + secs;
			if (double.IsInfinity(total) || double.IsNaN(total)) {
				return false;
			}
			seconds = total;
			return true;
		} else {
			if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hours)) {
				return false;
			}
			if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes >= 60) {
				return false;
			}
			if (!TryParseSecondSegment(parts[2], out var secs)) {
				return false;
			}
			var total = (hours * 3600d) + (minutes * 60d) + secs;
			if (double.IsInfinity(total) || double.IsNaN(total)) {
				return false;
			}
			seconds = total;
			return true;
		}
	}

	private static bool TryParseSecondSegment(string segment, out double seconds) {
		seconds = 0d;
		if (!double.TryParse(segment, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)) {
			return false;
		}
		if (double.IsNaN(parsed) || double.IsInfinity(parsed) || parsed < 0d || parsed >= 60d) {
			return false;
		}
		seconds = parsed;
		return true;
	}

	private static bool TryParseUnitFormat(string text, out double seconds) {
		seconds = 0d;
		var regex = UnitTokenRegex();
		var pos = 0;
		var seenCategories = new HashSet<UnitCategory>();
		var total = 0d;
		var matchedAny = false;

		while (pos < text.Length) {
			var match = regex.Match(text, pos);
			if (!match.Success) {
				return false;
			}

			matchedAny = true;
			var numText = match.Groups["num"].Value;
			var unitText = match.Groups["unit"].Value;

			if (!UnitMap.TryGetValue(unitText, out var unitInfo)) {
				return false;
			}
			if (!seenCategories.Add(unitInfo.Category)) {
				return false;
			}
			if (!double.TryParse(numText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
				|| double.IsNaN(number)
				|| double.IsInfinity(number)
				|| number < 0d) {
				return false;
			}

			total += number * unitInfo.Multiplier;
			if (double.IsNaN(total) || double.IsInfinity(total)) {
				return false;
			}

			pos = match.Index + match.Length;
		}

		if (!matchedAny) {
			return false;
		}

		seconds = total;
		return true;
	}
}