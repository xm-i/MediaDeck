using System.Globalization;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Tables.Metadata;

/// <summary>
/// メタデータエントリから撮影情報（<see cref="MediaCaptureInfo"/>）を読み取るクラス。
/// </summary>
public static class MediaCaptureInfoReader {
	/// <summary>
	/// 何も読み取れなかったことを表す撮影情報。
	/// </summary>
	public static MediaCaptureInfo Empty {
		get;
	} = new(null, null, null, null);

	/// <summary>
	/// 画像の撮影日時（EXIF DateTimeOriginal）のキー。
	/// </summary>
	public const string ImageDateTimeOriginalKey = "Exif SubIFD/Date/Time Original";

	/// <summary>
	/// 画像のデジタル化日時（EXIF DateTimeDigitized）のキー。撮影日時が無い場合に使う。
	/// </summary>
	public const string ImageDateTimeDigitizedKey = "Exif SubIFD/Date/Time Digitized";

	/// <summary>
	/// 画像のカメラメーカーのキー。
	/// </summary>
	public const string ImageMakeKey = "Exif IFD0/Make";

	/// <summary>
	/// 画像のカメラ機種のキー。
	/// </summary>
	public const string ImageModelKey = "Exif IFD0/Model";

	/// <summary>
	/// 画像のレンズ機種のキー。
	/// </summary>
	public const string ImageLensModelKey = "Exif SubIFD/Lens Model";

	/// <summary>
	/// 動画（コンテナ）の作成日時のキー。
	/// </summary>
	public const string VideoCreationTimeKey = "creation_time";

	/// <summary>
	/// iPhone などで撮影した動画の撮影日時（撮影した場所の時刻と時差）のキー。
	/// </summary>
	public const string VideoAppleCreationDateKey = "com.apple.quicktime.creationdate";

	private static readonly string[] VideoMakeKeys = ["com.apple.quicktime.make", "make"];

	private static readonly string[] VideoModelKeys = ["com.apple.quicktime.model", "model"];

	private static readonly string[] ExifDateTimeFormats = [
		"yyyy:MM:dd HH:mm:ss",
		"yyyy:MM:dd HH:mm:ss.FFFFFFF",
		"yyyy:MM:dd HH:mm",
		"yyyy-MM-dd HH:mm:ss",
		"yyyy-MM-dd'T'HH:mm:ss",
	];

	/// <summary>
	/// メディア種別とメタデータエントリから撮影情報を読み取ります。
	/// 画像は EXIF、動画はコンテナの作成日時（UTC をローカル時刻に変換）だけを見て、ファイルの日時には頼りません。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="entries">メタデータエントリ。</param>
	/// <returns>読み取った撮影情報。</returns>
	public static MediaCaptureInfo Read(MediaType mediaType, IEnumerable<MediaMetadataEntry>? entries) {
		if (entries is null) {
			return Empty;
		}

		return mediaType switch {
			MediaType.Image => ReadImage(ToDictionary(entries, StringComparer.Ordinal)),
			MediaType.Video => ReadVideo(ToDictionary(entries, StringComparer.OrdinalIgnoreCase)),
			_ => Empty,
		};
	}

	/// <summary>
	/// メディアアイテムのメタデータから撮影情報を読み取り、撮影情報の列へ反映します。
	/// </summary>
	/// <param name="mediaItem">対象のメディアアイテム。</param>
	public static void ApplyTo(MediaItem mediaItem) {
		ArgumentNullException.ThrowIfNull(mediaItem);
		var info = Read(mediaItem.MediaType, mediaItem.Metadata?.Entries);
		mediaItem.TakenTime = info.TakenTime;
		mediaItem.CameraMake = info.CameraMake;
		mediaItem.CameraModel = info.CameraModel;
		mediaItem.LensModel = info.LensModel;
	}

	/// <summary>
	/// EXIF 形式（例: <c>2024:05:01 12:34:56</c>）の日時文字列を解析します。EXIF の日時はタイムゾーンを持たないため、そのままローカル時刻として扱います。
	/// </summary>
	/// <param name="value">日時文字列。</param>
	/// <returns>解析した日時。解析できない場合や未設定（<c>0000:00:00</c> など）の場合は <c>null</c>。</returns>
	public static DateTime? TryParseExifDateTime(string? value) {
		if (string.IsNullOrWhiteSpace(value)) {
			return null;
		}
		if (!DateTime.TryParseExact(value.Trim(), ExifDateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var result)) {
			return null;
		}
		return DateTime.SpecifyKind(result, DateTimeKind.Unspecified);
	}

	/// <summary>
	/// 動画コンテナの作成日時（例: <c>2024-05-01T03:34:56.000000Z</c>）を解析し、ローカル時刻に変換します。
	/// タイムゾーンの無い値は UTC とみなします。
	/// </summary>
	/// <param name="value">日時文字列。</param>
	/// <returns>ローカル時刻の日時。解析できない場合や、未設定を表す 1970 年以前の値の場合は <c>null</c>。</returns>
	public static DateTime? TryParseVideoCreationTime(string? value) {
		if (string.IsNullOrWhiteSpace(value)) {
			return null;
		}
		if (!DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var result)) {
			return null;
		}
		// 作成日時を持たない動画は 1904 年（QuickTime の起点）や 1970 年（UNIX の起点）が入っていることがある
		if (result.UtcDateTime.Year <= 1970) {
			return null;
		}
		return DateTime.SpecifyKind(result.ToLocalTime().DateTime, DateTimeKind.Unspecified);
	}

	/// <summary>
	/// iPhone などが動画に記録する撮影日時（例: <c>2024-05-01T12:34:56+0900</c>）を解析します。
	/// 写真の EXIF と同じく、撮影した場所の時刻をそのまま使います。
	/// </summary>
	/// <param name="value">日時文字列。</param>
	/// <returns>撮影した場所の時刻。解析できない場合は <c>null</c>。</returns>
	public static DateTime? TryParseAppleCreationDate(string? value) {
		if (string.IsNullOrWhiteSpace(value)
			|| !DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var result)
			|| result.Year <= 1970) {
			return null;
		}
		return DateTime.SpecifyKind(result.DateTime, DateTimeKind.Unspecified);
	}

	/// <summary>
	/// 画像の EXIF から撮影情報を読み取ります。
	/// </summary>
	private static MediaCaptureInfo ReadImage(Dictionary<string, string> dict) {
		var taken = TryParseExifDateTime(Get(dict, ImageDateTimeOriginalKey))
			?? TryParseExifDateTime(Get(dict, ImageDateTimeDigitizedKey));
		return new(taken, Get(dict, ImageMakeKey), Get(dict, ImageModelKey), Get(dict, ImageLensModelKey));
	}

	/// <summary>
	/// 動画のコンテナのタグから撮影情報を読み取ります。
	/// </summary>
	private static MediaCaptureInfo ReadVideo(Dictionary<string, string> dict) {
		// iPhone の動画は、書き出しや切り取りをすると creation_time がその日時に変わるため、撮影日時の記録があれば優先する
		var taken = TryParseAppleCreationDate(Get(dict, VideoAppleCreationDateKey))
			?? TryParseVideoCreationTime(Get(dict, VideoCreationTimeKey));
		return new(taken, GetFirst(dict, VideoMakeKeys), GetFirst(dict, VideoModelKeys), null);
	}

	private static Dictionary<string, string> ToDictionary(IEnumerable<MediaMetadataEntry> entries, StringComparer comparer) {
		var dict = new Dictionary<string, string>(comparer);
		foreach (var entry in entries) {
			dict.TryAdd(entry.Key, entry.Value);
		}
		return dict;
	}

	private static string? Get(Dictionary<string, string> dict, string key) {
		if (!dict.TryGetValue(key, out var value)) {
			return null;
		}
		var trimmed = value.Trim().Trim('\0').Trim();
		return trimmed.Length == 0 ? null : trimmed;
	}

	private static string? GetFirst(Dictionary<string, string> dict, string[] keys) {
		foreach (var key in keys) {
			if (Get(dict, key) is { } value) {
				return value;
			}
		}
		return null;
	}
}