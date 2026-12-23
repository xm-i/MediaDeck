using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MediaDeck.MediaItemTypes.Video.Utils;

/// <summary>
/// 動画の解析結果（ffprobe のタグなど）を登録用の値に変換するクラス。
/// </summary>
public static partial class VideoMetadataFormatter {
	/// <summary>
	/// 位置情報を格納するタグ名。ffprobe の出力形式によっては "TAG:" の接頭辞が付くため、両方を対象にする。
	/// </summary>
	private static readonly string[] _locationTagNames = [
		"location",
		"com.apple.quicktime.location.ISO6709"
	];

	/// <summary>
	/// タグの一覧から位置情報（ISO 6709 形式）を探して座標に変換します。
	/// </summary>
	/// <param name="tagSets">探索するタグの一覧（優先順）</param>
	/// <returns>座標。見つからない・不正な場合は null</returns>
	public static (double Latitude, double Longitude, double? Altitude)? FindLocation(params IReadOnlyDictionary<string, string>?[] tagSets) {
		foreach (var tags in tagSets) {
			if (tags is null) {
				continue;
			}
			foreach (var (key, value) in tags) {
				var name = key.StartsWith("TAG:", StringComparison.OrdinalIgnoreCase) ? key[4..] : key;
				if (_locationTagNames.Contains(name, StringComparer.OrdinalIgnoreCase) && ParseIso6709(value) is { } location) {
					return location;
				}
			}
		}
		return null;
	}

	/// <summary>
	/// ISO 6709 形式の位置文字列（例: "+35.6586+139.7454+040.000/"）を座標に変換します。
	/// 小数点はカルチャに関係なく "." として解釈します。
	/// </summary>
	/// <param name="value">位置文字列</param>
	/// <returns>座標。形式が不正、または範囲外の場合は null</returns>
	public static (double Latitude, double Longitude, double? Altitude)? ParseIso6709(string? value) {
		if (string.IsNullOrWhiteSpace(value)) {
			return null;
		}
		var match = LocationRegex().Match(value.Trim());
		if (!match.Success) {
			return null;
		}
		if (!TryParseInvariant(match.Groups["lat"].Value, out var lat) || !TryParseInvariant(match.Groups["lon"].Value, out var lon)) {
			return null;
		}
		if (lat is < -90 or > 90 || lon is < -180 or > 180) {
			return null;
		}

		double? alt = null;
		if (match.Groups["alt"].Success && TryParseInvariant(match.Groups["alt"].Value, out var altValue)) {
			alt = altValue;
		}
		return (lat, lon, alt);
	}

	/// <summary>
	/// 再生時間を表示用の文字列（時:分:秒.ミリ秒）に変換します。24 時間以上でも時が 0 に戻りません。
	/// </summary>
	/// <param name="duration">再生時間</param>
	/// <returns>表示用の文字列</returns>
	public static string FormatDuration(TimeSpan duration) {
		return $"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}.{duration.Milliseconds:000}";
	}

	/// <summary>
	/// 回転情報を反映した、表示したときの幅と高さを取得します。
	/// </summary>
	/// <param name="width">回転する前の幅。不明な場合は null</param>
	/// <param name="height">回転する前の高さ。不明な場合は null</param>
	/// <param name="rotation">回転角度（度）。-90 のような負の値もある。回転情報がない場合は null</param>
	/// <returns>表示したときの幅と高さ。不明な場合は 0</returns>
	public static (int Width, int Height) GetDisplaySize(int? width, int? height, int? rotation) {
		var isSideways = Math.Abs(rotation.GetValueOrDefault() % 180) == 90;
		return isSideways ? (height ?? 0, width ?? 0) : (width ?? 0, height ?? 0);
	}

	/// <summary>
	/// 元の縦横比から、サムネイルを幅基準（横長）で縮小するかどうかを判定します。
	/// </summary>
	/// <param name="originalWidth">元の幅</param>
	/// <param name="originalHeight">元の高さ</param>
	/// <param name="width">サムネイルの幅</param>
	/// <param name="height">サムネイルの高さ</param>
	/// <returns>幅に合わせて縮小する場合は true、高さに合わせる場合は false</returns>
	public static bool IsWidthConstrained(int originalWidth, int originalHeight, int width, int height) {
		if (width <= 0 || height <= 0) {
			return width > 0;
		}
		return (double)originalWidth / width > (double)originalHeight / height;
	}

	/// <summary>
	/// カルチャに依存せずに小数を解析します。
	/// </summary>
	private static bool TryParseInvariant(string value, out double result) {
		return double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result)
			&& double.IsFinite(result);
	}

	[GeneratedRegex(@"^(?<lat>[\+-]\d+(\.\d+)?)(?<lon>[\+-]\d+(\.\d+)?)(?<alt>[\+-]\d+(\.\d+)?)?(CRS[^/]*)?/?$")]
	private static partial Regex LocationRegex();
}