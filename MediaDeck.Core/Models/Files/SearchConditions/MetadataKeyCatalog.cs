using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables.Metadata;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 既知のメタデータキーに対する型情報・比較演算子を提供するカタログ。
/// カタログに未登録のキーはテキスト扱い（含む / 一致）として返します。
/// </summary>
public static class MetadataKeyCatalog {
	private static readonly IReadOnlyList<SearchTypeComparison> TextOperators = [
		SearchTypeComparison.Contains,
		SearchTypeComparison.Equal,
	];

	private static readonly IReadOnlyList<SearchTypeComparison> ComparableOperators = [
		SearchTypeComparison.Equal,
		SearchTypeComparison.GreaterThan,
		SearchTypeComparison.GreaterThanOrEqual,
		SearchTypeComparison.LessThan,
		SearchTypeComparison.LessThanOrEqual,
	];

	private static readonly Dictionary<string, MetadataKeyDescriptor> Descriptors = Build();

	/// <summary>
	/// 指定されたメタデータキーに対応する記述子を取得します。
	/// 空文字列またはカタログ未登録のキーはテキスト型として返します。
	/// </summary>
	/// <param name="key">メタデータキー名。</param>
	/// <returns>メタデータキー記述子。</returns>
	public static MetadataKeyDescriptor GetDescriptor(string? key) {
		var trimmed = key?.Trim() ?? string.Empty;
		if (trimmed.Length > 0 && Descriptors.TryGetValue(trimmed, out var descriptor)) {
			return descriptor;
		}
		return new MetadataKeyDescriptor(trimmed, MetadataValueKind.Text, TextOperators);
	}

	private static Dictionary<string, MetadataKeyDescriptor> Build() {
		var list = new MetadataKeyDescriptor[] {
			// 整数
			Int("Exif SubIFD/ISO Speed Ratings"),
			Int("PageCount"),
			Int("Channels"),
			Int("SubtitleCount"),
			Int("Exif SubIFD/Exif Image Width", "px"),
			Int("Exif SubIFD/Exif Image Height", "px"),
			Int("JPEG/Image Width", "px"),
			Int("JPEG/Image Height", "px"),
			Int("PNG-IHDR/Image Width", "px"),
			Int("PNG-IHDR/Image Height", "px"),

			// F値
			FNumber("Exif SubIFD/F-Number"),
			FNumber("Exif SubIFD/Aperture Value"),
			FNumber("Exif SubIFD/Max Aperture Value"),

			// 小数・単位付き数値
			Decimal("Exif SubIFD/Focal Length", "mm"),
			Decimal("Exif SubIFD/Focal Length 35", "mm"),
			Decimal("Exif SubIFD/Exposure Bias Value", "EV"),
			Decimal("Exif SubIFD/Digital Zoom Ratio"),
			Decimal("FrameRate", "fps"),
			Decimal("BitRate", "kbps"),

			// シャッター速度
			ExposureTime("Exif SubIFD/Exposure Time"),
			ExposureTime("Exif SubIFD/Shutter Speed Value"),

			// 日時
			Date("Exif SubIFD/Date/Time Original"),
			Date("Exif SubIFD/Date/Time Digitized"),
			Date("Exif IFD0/Date/Time"),
			Date("GPS/GPS Date Stamp"),
			Date("creation_time"),
		};

		return list.ToDictionary(d => d.Key, StringComparer.OrdinalIgnoreCase);
	}

	private static MetadataKeyDescriptor Int(string key, string? unit = null) {
		return new(key, MetadataValueKind.Integer, ComparableOperators, unit);
	}

	private static MetadataKeyDescriptor Decimal(string key, string? unit = null) {
		return new(key, MetadataValueKind.Decimal, ComparableOperators, unit);
	}

	private static MetadataKeyDescriptor FNumber(string key) {
		return new(key, MetadataValueKind.FNumber, ComparableOperators, "f/");
	}

	private static MetadataKeyDescriptor ExposureTime(string key) {
		return new(key, MetadataValueKind.ExposureTime, ComparableOperators, "sec");
	}

	private static MetadataKeyDescriptor Date(string key) {
		return new(key, MetadataValueKind.DateTime, ComparableOperators);
	}
}