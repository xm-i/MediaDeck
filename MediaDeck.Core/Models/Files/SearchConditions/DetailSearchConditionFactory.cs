using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables.Metadata;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 詳細ペインに表示される各種プロパティ・メタデータ・見出し項目から検索条件を生成するファクトリ。
/// </summary>
public static class DetailSearchConditionFactory {
	/// <summary>
	/// ページ数（アーカイブでは画像数）を表すメタデータキー。
	/// </summary>
	private const string PageCountKey = "PageCount";

	/// <summary>
	/// 時刻を含まない日付文字列の厳密書式（EXIF の <c>yyyy:MM:dd</c> は区切りにコロンを含むため別途判定する）。
	/// </summary>
	private static readonly string[] DateOnlyFormats = [
		"yyyy:MM:dd",
		"yyyy-MM-dd",
	];

	/// <summary>
	/// 指定した日時プロパティと粒度から検索条件を生成します。
	/// </summary>
	/// <param name="propertyName">対象プロパティ名（<see cref="MediaItemPropertyCatalog"/> の名前）。</param>
	/// <param name="dateTime">基準の日時。</param>
	/// <param name="precision">検索範囲の粒度（未定義値は <see cref="DetailDateSearchPrecision.Day"/> として扱う）。</param>
	/// <returns>生成された検索条件一覧。</returns>
	public static IReadOnlyList<ISearchCondition> CreateDatePropertyConditions(
		string propertyName,
		DateTime dateTime,
		DetailDateSearchPrecision precision) {
		if (string.IsNullOrWhiteSpace(propertyName)) {
			return [];
		}

		return [
			.. BuildDateRangeTerms(dateTime, precision)
				.Select(term => (ISearchCondition)CreatePropertyCondition(propertyName, term.Operator, term.Value)),
		];
	}

	/// <summary>
	/// カメラ名から検索条件を生成します。機種名がある場合は機種名を優先し、なければメーカー名を使います。
	/// </summary>
	/// <param name="cameraMake">カメラのメーカー名。</param>
	/// <param name="cameraModel">カメラの機種名。</param>
	/// <returns>生成された検索条件一覧。どちらも空の場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateCameraConditions(string? cameraMake, string? cameraModel) {
		if (!string.IsNullOrWhiteSpace(cameraModel)) {
			return [CreatePropertyCondition("CameraModel", SearchTypeComparison.Equal, cameraModel.Trim())];
		}
		if (!string.IsNullOrWhiteSpace(cameraMake)) {
			return [CreatePropertyCondition("CameraMake", SearchTypeComparison.Equal, cameraMake.Trim())];
		}
		return [];
	}

	/// <summary>
	/// レンズ名から検索条件を生成します。
	/// </summary>
	/// <param name="lensModel">レンズの機種名。</param>
	/// <returns>生成された検索条件一覧。空の場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateLensConditions(string? lensModel) {
		return string.IsNullOrWhiteSpace(lensModel)
			? []
			: [CreatePropertyCondition("LensModel", SearchTypeComparison.Equal, lensModel.Trim())];
	}

	/// <summary>
	/// 解像度（幅と高さの両方）から検索条件を生成します。
	/// </summary>
	/// <param name="resolution">解像度。</param>
	/// <returns>生成された検索条件一覧。幅または高さが 0 以下の場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateResolutionConditions(ComparableSize? resolution) {
		if (resolution is not { Width: > 0, Height: > 0 } size) {
			return [];
		}
		return [
			CreatePropertyCondition("Width", SearchTypeComparison.Equal, size.Width.ToString(CultureInfo.InvariantCulture)),
			CreatePropertyCondition("Height", SearchTypeComparison.Equal, size.Height.ToString(CultureInfo.InvariantCulture)),
		];
	}

	/// <summary>
	/// ファイルサイズから検索条件を生成します。画面表示と同じ丸め幅で一致するよう単位付きで指定します。
	/// </summary>
	/// <param name="fileSize">ファイルサイズ（バイト）。</param>
	/// <returns>生成された検索条件一覧。</returns>
	public static IReadOnlyList<ISearchCondition> CreateFileSizeConditions(long fileSize) {
		var formatted = FileSizeText.Format(fileSize, CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);
		return [CreatePropertyCondition("FileSize", SearchTypeComparison.Equal, formatted)];
	}

	/// <summary>
	/// 動画の再生時間から検索条件を生成します。画面表示と同じ 1 秒幅で一致するよう秒単位で切り捨てて指定します。
	/// </summary>
	/// <param name="duration">再生時間（秒）。</param>
	/// <returns>生成された検索条件一覧。値がない、または無効な値の場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateDurationConditions(double? duration) {
		if (duration is not { } d || !double.IsFinite(d) || d < 0) {
			return [];
		}
		return [CreatePropertyCondition("Duration", SearchTypeComparison.Equal, DurationText.Format(Math.Truncate(d)))];
	}

	/// <summary>
	/// PDF のページ数、またはアーカイブ内のファイル数から検索条件を生成します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="fileCount">ページ数またはファイル数。</param>
	/// <returns>生成された検索条件一覧。対象外の種別または値がない場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateFileCountConditions(MediaType mediaType, int? fileCount) {
		if (fileCount is not { } count || mediaType is not (MediaType.Pdf or MediaType.Archive)) {
			return [];
		}
		return [
			CreatePropertyCondition("MediaType", SearchTypeComparison.Equal, mediaType.ToString()),
			new MetadataSearchCondition {
				Key = PageCountKey,
				Operator = SearchTypeComparison.Equal,
				Value = count.ToString(CultureInfo.InvariantCulture),
				IsConfigured = true,
			},
		];
	}

	/// <summary>
	/// 使用回数から検索条件を生成します。
	/// </summary>
	/// <param name="usageCount">使用回数。</param>
	/// <returns>生成された検索条件一覧。</returns>
	public static IReadOnlyList<ISearchCondition> CreateUsageCountConditions(int usageCount) {
		return [CreatePropertyCondition("UsageCount", SearchTypeComparison.Equal, usageCount.ToString(CultureInfo.InvariantCulture))];
	}

	/// <summary>
	/// 説明文から検索条件を生成します。DB 値と厳密に一致させるため前後の空白は削りません。
	/// </summary>
	/// <param name="description">説明文。</param>
	/// <returns>生成された検索条件一覧。空白のみの場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateDescriptionConditions(string? description) {
		return string.IsNullOrWhiteSpace(description)
			? []
			: [CreatePropertyCondition("Description", SearchTypeComparison.Equal, description)];
	}

	/// <summary>
	/// 同じフォルダ直下（サブフォルダを含まない）の検索条件を生成します。
	/// </summary>
	/// <param name="directoryPath">フォルダパス。</param>
	/// <returns>生成された検索条件一覧。空白のみの場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateFolderConditions(string? directoryPath) {
		return string.IsNullOrWhiteSpace(directoryPath)
			? []
			: [new FolderSearchCondition { FolderPath = directoryPath, IncludeSubDirectories = false }];
	}

	/// <summary>
	/// 評価から検索条件を生成します。未評価（DB の <c>-1</c> など）は <c>0</c> として扱います。
	/// </summary>
	/// <param name="rate">評価。</param>
	/// <returns>生成された検索条件一覧。</returns>
	public static IReadOnlyList<ISearchCondition> CreateRateConditions(int rate) {
		var value = RateDisplayUtility.IsUnrated(rate) ? "0" : rate.ToString(CultureInfo.InvariantCulture);
		return [CreatePropertyCondition("Rate", SearchTypeComparison.Equal, value)];
	}

	/// <summary>
	/// 指定したメタデータ項目（キー・値）で一致検索できるかどうかを判定します。
	/// </summary>
	/// <param name="key">メタデータキー。</param>
	/// <param name="value">メタデータ値。</param>
	/// <returns>検索できる場合は <see langword="true"/>。</returns>
	public static bool CanSearchMetadata(string? key, string? value) {
		if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)) {
			return false;
		}
		var trimmedKey = key.Trim();
		if (!SqliteLikePattern.IsWithinPatternLimit(SqliteLikePattern.Escape(trimmedKey))) {
			return false;
		}
		var descriptor = MetadataKeyCatalog.GetDescriptor(trimmedKey);
		return descriptor.ValueKind switch {
			MetadataValueKind.Text => SqliteLikePattern.IsWithinPatternLimit(SqliteLikePattern.Escape(value)),
			MetadataValueKind.DateTime => MetadataValueParser.TryParseDate(value) is not null,
			_ => MetadataValueParser.TryParseNumber(value, descriptor.ValueKind) is not null,
		};
	}

	/// <summary>
	/// 指定したメタデータ項目（キー・値）と日時粒度から検索条件を生成します。
	/// </summary>
	/// <param name="key">メタデータキー。</param>
	/// <param name="value">メタデータ値。</param>
	/// <param name="datePrecision">日時型キーで使う検索範囲の粒度。</param>
	/// <returns>生成された検索条件一覧。検索できない値の場合は空。</returns>
	public static IReadOnlyList<ISearchCondition> CreateMetadataConditions(
		string? key,
		string? value,
		DetailDateSearchPrecision datePrecision) {
		if (!CanSearchMetadata(key, value)) {
			return [];
		}

		var trimmedKey = key!.Trim();
		var descriptor = MetadataKeyCatalog.GetDescriptor(trimmedKey);
		if (descriptor.ValueKind != MetadataValueKind.DateTime) {
			return [
				new MetadataSearchCondition {
					Key = trimmedKey,
					Operator = SearchTypeComparison.Equal,
					Value = value!,
					IsConfigured = true,
				},
			];
		}

		var parsedDate = MetadataValueParser.TryParseDate(value)!;
		// 値自体に時刻が含まれない場合（例: GPS Date Stamp）、時・分・秒の指定は日単位へ丸める
		var effectivePrecision = IsDateOnlyText(value) && datePrecision is DetailDateSearchPrecision.Hour or DetailDateSearchPrecision.Minute or DetailDateSearchPrecision.Second
			? DetailDateSearchPrecision.Day
			: datePrecision;

		return [
			.. BuildDateRangeTerms(parsedDate.Value, effectivePrecision)
				.Select(term => (ISearchCondition)new MetadataSearchCondition {
					Key = trimmedKey,
					Operator = term.Operator,
					Value = term.Value,
					IsConfigured = true,
				}),
		];
	}

	/// <summary>
	/// 文字列が時刻を含まない日付のみの形式（<c>yyyy:MM:dd</c> または <c>yyyy-MM-dd</c>）かどうかを判定します。
	/// </summary>
	/// <param name="raw">判定対象の文字列。</param>
	/// <returns>日付のみの形式の場合は <see langword="true"/>。</returns>
	internal static bool IsDateOnlyText(string? raw) {
		if (string.IsNullOrWhiteSpace(raw)) {
			return false;
		}
		var trimmed = raw.Trim().Trim('\0').Trim();
		return DateTime.TryParseExact(
			trimmed,
			DateOnlyFormats,
			CultureInfo.InvariantCulture,
			DateTimeStyles.AllowWhiteSpaces,
			out _);
	}

	/// <summary>
	/// 粒度に応じた日時の比較演算子・文字列ペアを生成します。
	/// </summary>
	/// <param name="dateTime">基準の日時。</param>
	/// <param name="precision">検索範囲の粒度。</param>
	/// <returns>AND 結合して使う比較条件の列。</returns>
	private static (SearchTypeComparison Operator, string Value)[] BuildDateRangeTerms(
		DateTime dateTime,
		DetailDateSearchPrecision precision) {
		var resolved = Enum.IsDefined(precision) ? precision : DetailDateSearchPrecision.Day;
		switch (resolved) {
			case DetailDateSearchPrecision.Year:
				if (dateTime.Year == 9999) {
					return [
						(SearchTypeComparison.GreaterThanOrEqual, "9999-01-01"),
						(SearchTypeComparison.LessThanOrEqual, "9999-12-31"),
					];
				}
				return [
					(SearchTypeComparison.GreaterThanOrEqual, string.Create(CultureInfo.InvariantCulture, $"{dateTime.Year:D4}-01-01")),
					(SearchTypeComparison.LessThan, string.Create(CultureInfo.InvariantCulture, $"{dateTime.Year + 1:D4}-01-01")),
				];
			case DetailDateSearchPrecision.Month: {
					var start = new DateTime(dateTime.Year, dateTime.Month, 1);
					if (dateTime is { Year: 9999, Month: 12 }) {
						return [
							(SearchTypeComparison.GreaterThanOrEqual, "9999-12-01"),
						(SearchTypeComparison.LessThanOrEqual, "9999-12-31"),
					];
					}
					var end = start.AddMonths(1);
					return [
						(SearchTypeComparison.GreaterThanOrEqual, FormatDate(start)),
					(SearchTypeComparison.LessThan, FormatDate(end)),
				];
				}
			case DetailDateSearchPrecision.Hour: {
					var start = new DateTime(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, 0, 0);
					if (start == new DateTime(9999, 12, 31, 23, 0, 0)) {
						return [(SearchTypeComparison.GreaterThanOrEqual, FormatDateTime(start))];
					}
					return [
						(SearchTypeComparison.GreaterThanOrEqual, FormatDateTime(start)),
					(SearchTypeComparison.LessThan, FormatDateTime(start.AddHours(1))),
				];
				}
			case DetailDateSearchPrecision.Minute: {
					var start = new DateTime(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, dateTime.Minute, 0);
					if (start == new DateTime(9999, 12, 31, 23, 59, 0)) {
						return [(SearchTypeComparison.GreaterThanOrEqual, FormatDateTime(start))];
					}
					return [
						(SearchTypeComparison.GreaterThanOrEqual, FormatDateTime(start)),
					(SearchTypeComparison.LessThan, FormatDateTime(start.AddMinutes(1))),
				];
				}
			case DetailDateSearchPrecision.Second: {
					var start = new DateTime(dateTime.Year, dateTime.Month, dateTime.Day, dateTime.Hour, dateTime.Minute, dateTime.Second);
					if (start == new DateTime(9999, 12, 31, 23, 59, 59)) {
						return [(SearchTypeComparison.GreaterThanOrEqual, FormatDateTime(start))];
					}
					return [
						(SearchTypeComparison.GreaterThanOrEqual, FormatDateTime(start)),
					(SearchTypeComparison.LessThan, FormatDateTime(start.AddSeconds(1))),
				];
				}
			default:
				return [(SearchTypeComparison.Equal, FormatDate(dateTime))];
		}
	}

	private static string FormatDate(DateTime dateTime) {
		return dateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	private static string FormatDateTime(DateTime dateTime) {
		return dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
	}

	private static PropertySearchCondition CreatePropertyCondition(string propertyName, SearchTypeComparison comparison, string value) {
		return new PropertySearchCondition {
			PropertyName = propertyName,
			Operator = comparison,
			Value = value,
			IsConfigured = true,
		};
	}
}