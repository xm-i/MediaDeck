using System.Globalization;
using System.Text.RegularExpressions;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 「600」「10:00」「1h30m」のような再生時間表記のパースとフォーマットを行うユーティリティ。
/// </summary>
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
	};

	[GeneratedRegex(@"\G\s*(?<num>(?:\d+(?:\.\d+)?|\.\d+))\s*(?<unit>[A-Za-z]+)", RegexOptions.CultureInvariant)]
	private static partial Regex UnitTokenRegex();

	/// <summary>
	/// 再生時間表記を秒数に変換します。単位が無い数値のみの場合は秒とみなします。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>600</c>、<c>10:00</c>、<c>1:30:00</c>、<c>10m</c>、<c>1h30m</c>）。</param>
	/// <param name="seconds">変換後の秒数。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	public static bool TryParse(string? text, out double seconds) {
		seconds = 0d;
		if (string.IsNullOrWhiteSpace(text)) {
			return false;
		}

		var trimmed = text.Trim();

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