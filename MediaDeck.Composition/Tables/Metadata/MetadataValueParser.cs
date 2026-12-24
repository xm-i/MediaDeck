using System.Globalization;
using System.Text.RegularExpressions;
using MediaDeck.Common.Utilities;

namespace MediaDeck.Composition.Tables.Metadata;

/// <summary>
/// メタデータ（JSON 列）の文字列表現を、検索比較用の数値・日時へ解析するパーサー。
/// </summary>
public static partial class MetadataValueParser {
	private static readonly string[] DateOnlyFormats = [
		"yyyy:MM:dd",
		"yyyy-MM-dd",
	];

	[GeneratedRegex(@"^(?:[fF]\s*/?\s*)?(\d+(?:\.\d+)?)(?:\s*[a-zA-Z]+)?$")]
	private static partial Regex FNumberRegex();

	[GeneratedRegex(@"^(\d+(?:\.\d+)?)(?:\s*/\s*(\d+(?:\.\d+)?))?(?:\s*[a-zA-Z]+)?$")]
	private static partial Regex ExposureTimeRegex();

	[GeneratedRegex(@"^([+-]?\d+(?:\.\d+)?)(?:\s*/\s*(\d+(?:\.\d+)?))?(?:\s*[a-zA-Z°%]+(?:\s+[a-zA-Z°%]+)*)?$")]
	private static partial Regex NumberWithUnitRegex();

	/// <summary>
	/// 指定した種別としてメタデータ値文字列から数値を解析します。
	/// </summary>
	/// <param name="raw">メタデータ値文字列。</param>
	/// <param name="kind">値の種別。</param>
	/// <returns>解析できた数値。解析できない場合は <c>null</c>。</returns>
	/// <remarks>
	/// メタデータの説明文字列は登録時の Windows の地域設定で書式化されるため、カンマの小数点（<c>f/2,8</c>、<c>29,97 fps</c>）も受け付ける。
	/// 判定規則は <see cref="DecimalSeparatorNormalizer"/> を参照（<c>1,600</c> のように区別できない場合は桁区切りとみなす）。
	/// </remarks>
	public static double? TryParseNumber(string? raw, MetadataValueKind kind) {
		var normalized = Normalize(raw);
		if (normalized is null) {
			return null;
		}
		var trimmed = DecimalSeparatorNormalizer.Normalize(normalized, '.');

		return kind switch {
			MetadataValueKind.FNumber => ParseFNumber(trimmed),
			MetadataValueKind.ExposureTime => ParseExposureTime(trimmed),
			MetadataValueKind.Integer => ParseNumeric(trimmed, integerOnly: true),
			MetadataValueKind.Decimal => ParseNumeric(trimmed, integerOnly: false),
			_ => null,
		};
	}

	/// <summary>
	/// メタデータ値文字列から日時を解析します。
	/// </summary>
	/// <param name="raw">メタデータ値文字列。</param>
	/// <returns>解析できた日時。解析できない場合は <c>null</c>。</returns>
	public static DateTime? TryParseDate(string? raw) {
		var trimmed = Normalize(raw);
		if (trimmed is null) {
			return null;
		}

		if (MediaCaptureInfoReader.TryParseExifDateTime(trimmed) is { } exifDate) {
			return exifDate;
		}

		if (DateTime.TryParseExact(trimmed, DateOnlyFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var dateOnly)) {
			return DateTime.SpecifyKind(dateOnly, DateTimeKind.Unspecified);
		}

		return MediaCaptureInfoReader.TryParseVideoCreationTime(trimmed);
	}

	/// <summary>
	/// メタデータ値文字列から日時の Ticks を解析します。
	/// </summary>
	/// <param name="raw">メタデータ値文字列。</param>
	/// <returns>解析できた日時の Ticks。解析できない場合は <c>null</c>。</returns>
	public static long? TryParseDateTicks(string? raw) {
		return TryParseDate(raw)?.Ticks;
	}

	private static string? Normalize(string? raw) {
		if (string.IsNullOrWhiteSpace(raw)) {
			return null;
		}
		var trimmed = raw.Trim().Trim('\0').Trim();
		return trimmed.Length == 0 ? null : trimmed;
	}

	private static double? ParseFNumber(string trimmed) {
		var match = FNumberRegex().Match(trimmed);
		if (!match.Success) {
			return null;
		}
		if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) {
			return null;
		}
		return double.IsFinite(value) && value >= 0 ? value : null;
	}

	private static double? ParseExposureTime(string trimmed) {
		var match = ExposureTimeRegex().Match(trimmed);
		if (!match.Success) {
			return null;
		}
		if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator)) {
			return null;
		}
		if (match.Groups[2].Success) {
			if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator) || denominator <= 0) {
				return null;
			}
			var ratio = numerator / denominator;
			return double.IsFinite(ratio) && ratio >= 0 ? ratio : null;
		}
		return double.IsFinite(numerator) && numerator >= 0 ? numerator : null;
	}

	private static double? ParseNumeric(string trimmed, bool integerOnly) {
		var match = NumberWithUnitRegex().Match(trimmed);
		if (!match.Success) {
			return null;
		}
		if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator)) {
			return null;
		}
		double value;
		if (match.Groups[2].Success) {
			if (!double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator) || denominator <= 0) {
				return null;
			}
			value = numerator / denominator;
		} else {
			value = numerator;
		}
		if (!double.IsFinite(value)) {
			return null;
		}
		if (integerOnly && !double.IsInteger(value)) {
			return null;
		}
		return value;
	}
}