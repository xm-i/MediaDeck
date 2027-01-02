using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// フィルター項目の表示名・カテゴリ名・アイコン・要約テキストを生成するヘルパークラス。
/// </summary>
public static class FilterItemDisplayHelper {
	/// <summary>
	/// フィルター項目を多言語対応された表示テキストへ変換します。
	/// </summary>
	/// <param name="filterItem">フィルター項目オブジェクト。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。名前を出すために使う。</param>
	/// <returns>表示テキスト。</returns>
	public static string FormatDisplayText(IFilterItemObject filterItem, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		switch (filterItem) {
			case ExistsFilterItemObject ef:
				return ef.Exists
					? stringProvider.GetString("FilterItem_Exists_True")
					: stringProvider.GetString("FilterItem_Exists_False");

			case FilePathFilterItemObject fpf:
				return fpf.SearchType == SearchTypeInclude.Include
					? stringProvider.GetString("FilterItem_FilePath_Include", fpf.Text)
					: stringProvider.GetString("FilterItem_FilePath_Exclude", fpf.Text);

			case FolderGroupFilterItemObject fgf:
				return fgf.SearchType == SearchTypeInclude.Include
					? stringProvider.GetString("FilterItem_FolderGroup_Include")
					: stringProvider.GetString("FilterItem_FolderGroup_Exclude");

			case LocationFilterItemObject lf:
				if (lf.Text != null) {
					return stringProvider.GetString("FilterItem_Location_Text", lf.Text);
				}
				if (lf.Contains is { } b) {
					return b
						? stringProvider.GetString("FilterItem_Location_Contains_True")
						: stringProvider.GetString("FilterItem_Location_Contains_False");
				}
				if (lf.TryGetRange(out var south, out var north, out var west, out var east)) {
					return stringProvider.GetString(
						"FilterItem_Location_Range",
						GpsLocationExtensions.ToDegreeText(south),
						GpsLocationExtensions.ToDegreeText(north),
						GpsLocationExtensions.ToDegreeText(west),
						GpsLocationExtensions.ToDegreeText(east));
				}
				return stringProvider.GetString("FilterItem_Invalid");

			case MediaTypeFilterItemObject mtf:
				return mtf.MediaType switch {
					MediaType.Image => stringProvider.GetString("FilterItem_MediaType_Image"),
					MediaType.Video => stringProvider.GetString("FilterItem_MediaType_Video"),
					MediaType.Pdf => stringProvider.GetString("FilterItem_MediaType_Pdf"),
					MediaType.Archive => stringProvider.GetString("FilterItem_MediaType_Archive"),
					MediaType.FolderGroup => stringProvider.GetString("FilterItem_MediaType_FolderGroup"),
					_ => stringProvider.GetString("FilterItem_Invalid")
				};

			case RateFilterItemObject rf:
				var rateKey = rf.SearchType switch {
					SearchTypeComparison.GreaterThan => "FilterItem_Rate_GreaterThan",
					SearchTypeComparison.GreaterThanOrEqual => "FilterItem_Rate_GreaterThanOrEqual",
					SearchTypeComparison.Equal => "FilterItem_Rate_Equal",
					SearchTypeComparison.LessThanOrEqual => "FilterItem_Rate_LessThanOrEqual",
					SearchTypeComparison.LessThan => "FilterItem_Rate_LessThan",
					_ => throw new ArgumentOutOfRangeException(nameof(filterItem), rf.SearchType, "Unsupported comparison search type.")
				};
				return stringProvider.GetString(rateKey, rf.Rate);

			case ResolutionFilterItemObject resolutionFilter:
				var resOp = resolutionFilter.SearchType switch {
					SearchTypeComparison.GreaterThan => "GreaterThan",
					SearchTypeComparison.GreaterThanOrEqual => "GreaterThanOrEqual",
					SearchTypeComparison.Equal => "Equal",
					SearchTypeComparison.LessThanOrEqual => "LessThanOrEqual",
					SearchTypeComparison.LessThan => "LessThan",
					_ => throw new ArgumentOutOfRangeException(nameof(filterItem), resolutionFilter.SearchType, "Unsupported comparison search type.")
				};

				if (resolutionFilter.Width is { } w) {
					return stringProvider.GetString($"FilterItem_Resolution_Width_{resOp}", w);
				}
				if (resolutionFilter.Height is { } h) {
					return stringProvider.GetString($"FilterItem_Resolution_Height_{resOp}", h);
				}
				if (resolutionFilter.Resolution is { } r) {
					return stringProvider.GetString($"FilterItem_Resolution_Area_{resOp}", r);
				}
				return stringProvider.GetString("FilterItem_Invalid");

			case DurationFilterItemObject df:
				if (df.MinSeconds is { } min && df.MaxSeconds is { } max) {
					return stringProvider.GetString("FilterItem_Duration_Range", DurationText.Format(min), DurationText.Format(max));
				}
				if (df.MinSeconds is { } minOnly) {
					return stringProvider.GetString("FilterItem_Duration_Min", DurationText.Format(minOnly));
				}
				if (df.MaxSeconds is { } maxOnly) {
					return stringProvider.GetString("FilterItem_Duration_Max", DurationText.Format(maxOnly));
				}
				return stringProvider.GetString("FilterItem_Invalid");

			case TagFilterItemObject tf:
				return tf.SearchType == SearchTypeInclude.Include
					? stringProvider.GetString("FilterItem_Tag_Include", tf.TagName)
					: stringProvider.GetString("FilterItem_Tag_Exclude", tf.TagName);

			case FavoriteFilterItemObject favorite:
				return stringProvider.GetString(favorite.IsFavorite ? "FilterItem_Favorite_True" : "FilterItem_Favorite_False");

			case DateTimeFilterItemObject dateTime:
				return FormatDateTime(dateTime, stringProvider);

			case FileSizeFilterItemObject fileSize:
				return FormatRange("FilterItem_FileSize", fileSize.MinBytes, fileSize.MaxBytes, FileSizeText.Format, stringProvider);

			case ExtensionFilterItemObject extension:
				return stringProvider.GetString(
					extension.SearchType == SearchTypeInclude.Include ? "FilterItem_Extension_Include" : "FilterItem_Extension_Exclude",
					stringProvider.JoinList(extension.Extensions));

			case UsageCountFilterItemObject usageCount:
				return FormatUsageCount(usageCount, stringProvider);

			case CameraFilterItemObject camera:
				return stringProvider.GetString(
					$"FilterItem_{camera.Target}_{(camera.SearchType == SearchTypeInclude.Include ? "Include" : "Exclude")}",
					camera.Text);

			case DescriptionFilterItemObject description:
				return FormatDescription(description, stringProvider);

			case CustomPropertyFilterItemObject customProperty:
				return FormatCustomProperty(customProperty, stringProvider, customProperties);

			case TagPresenceFilterItemObject tagPresence:
				return stringProvider.GetString(tagPresence.HasTags ? "FilterItem_TagPresence_True" : "FilterItem_TagPresence_False");

			case OrientationFilterItemObject orientation:
				return stringProvider.GetString($"FilterItem_Orientation_{orientation.Orientation}");

			case HealthStatusFilterItemObject healthStatus:
				return stringProvider.GetString($"FilterItem_HealthStatus_{healthStatus.Status}");

			case CloudOnlyFilterItemObject cloudOnly:
				return stringProvider.GetString(cloudOnly.IsCloudOnly ? "FilterItem_CloudOnly_True" : "FilterItem_CloudOnly_False");

			default:
				// IFilterItemObject.DisplayName はログ用の英語の説明のため、画面には出さない
				return stringProvider.GetString("FilterItem_Unknown");
		}
	}

	/// <summary>
	/// 日時のフィルターの表示テキストを生成します。
	/// </summary>
	/// <param name="filter">日時のフィルター項目。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示テキスト。</returns>
	private static string FormatDateTime(DateTimeFilterItemObject filter, IStringProvider stringProvider) {
		var target = stringProvider.GetString($"SearchProperty_{filter.Target}");
		switch (filter.Mode) {
			case DateTimeFilterMode.HasValue:
				return stringProvider.GetString("FilterItem_DateTime_HasValue", target);
			case DateTimeFilterMode.HasNoValue:
				return stringProvider.GetString("FilterItem_DateTime_HasNoValue", target);
			case DateTimeFilterMode.Within when filter.Amount is { } amount:
				return stringProvider.GetString("FilterItem_DateTime_Within", target, FormatPeriod(amount, filter.Unit, stringProvider));
			case DateTimeFilterMode.Before when filter.Amount is { } amount:
				return stringProvider.GetString("FilterItem_DateTime_Before", target, FormatPeriod(amount, filter.Unit, stringProvider));
			case DateTimeFilterMode.Range when filter.From is { } from && filter.To is { } to:
				return stringProvider.GetString("FilterItem_DateTime_Range", target, FormatDate(from), FormatDate(to));
			case DateTimeFilterMode.Range when filter.From is { } from:
				return stringProvider.GetString("FilterItem_DateTime_From", target, FormatDate(from));
			case DateTimeFilterMode.Range when filter.To is { } to:
				return stringProvider.GetString("FilterItem_DateTime_To", target, FormatDate(to));
			default:
				return stringProvider.GetString("FilterItem_Invalid");
		}
	}

	/// <summary>
	/// 今日からの長さを「30 日」のような表示テキストにします。
	/// </summary>
	/// <param name="amount">長さ。</param>
	/// <param name="unit">長さの単位。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示テキスト。</returns>
	private static string FormatPeriod(int amount, DateTimeFilterUnit unit, IStringProvider stringProvider) {
		return unit switch {
			DateTimeFilterUnit.Day => stringProvider.GetPluralString("FilterItem_Period_Day", amount),
			DateTimeFilterUnit.Week => stringProvider.GetPluralString("FilterItem_Period_Week", amount),
			DateTimeFilterUnit.Month => stringProvider.GetPluralString("FilterItem_Period_Month", amount),
			DateTimeFilterUnit.Year => stringProvider.GetPluralString("FilterItem_Period_Year", amount),
			_ => throw new ArgumentOutOfRangeException(nameof(unit), unit, null),
		};
	}

	/// <summary>
	/// 日付を表示テキストにします。
	/// </summary>
	/// <param name="date">日付。</param>
	/// <returns>表示テキスト。</returns>
	private static string FormatDate(DateOnly date) {
		return date.ToString("d", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 値の範囲のフィルターの表示テキストを生成します。
	/// </summary>
	/// <typeparam name="T">値の型。</typeparam>
	/// <param name="baseKey">リソースキーの、<c>_Range</c>・<c>_Min</c>・<c>_Max</c> より前の部分。</param>
	/// <param name="min">下限。</param>
	/// <param name="max">上限。</param>
	/// <param name="format">値を表示テキストにする処理。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示テキスト。</returns>
	private static string FormatRange<T>(string baseKey, T? min, T? max, Func<T, string> format, IStringProvider stringProvider) where T : struct {
		return (min, max) switch {
			(T minValue, T maxValue) => stringProvider.GetString($"{baseKey}_Range", format(minValue), format(maxValue)),
			(T minValue, null) => stringProvider.GetString($"{baseKey}_Min", format(minValue)),
			(null, T maxValue) => stringProvider.GetString($"{baseKey}_Max", format(maxValue)),
			_ => stringProvider.GetString("FilterItem_Invalid"),
		};
	}

	/// <summary>
	/// 使用回数のフィルターの表示テキストを生成します。
	/// </summary>
	/// <param name="filter">使用回数のフィルター項目。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示テキスト。</returns>
	private static string FormatUsageCount(UsageCountFilterItemObject filter, IStringProvider stringProvider) {
		if (filter.Max == 0) {
			return stringProvider.GetString("FilterItem_UsageCount_Zero");
		}
		return filter.Min is { } count && filter.Max == count
			? stringProvider.GetString("FilterItem_UsageCount_Equal", count)
			: FormatRange("FilterItem_UsageCount", filter.Min, filter.Max, x => x.ToString("N0", CultureInfo.CurrentCulture), stringProvider);
	}

	/// <summary>
	/// 説明のフィルターの表示テキストを生成します。
	/// </summary>
	/// <param name="filter">説明のフィルター項目。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示テキスト。</returns>
	private static string FormatDescription(DescriptionFilterItemObject filter, IStringProvider stringProvider) {
		var include = filter.SearchType == SearchTypeInclude.Include;
		return filter.Text is { } text
			? stringProvider.GetString(include ? "FilterItem_Description_Include" : "FilterItem_Description_Exclude", text)
			: stringProvider.GetString(include ? "FilterItem_Description_HasValue" : "FilterItem_Description_HasNoValue");
	}

	/// <summary>
	/// カスタムプロパティのフィルターの表示テキストを生成します。
	/// </summary>
	/// <param name="filter">カスタムプロパティのフィルター項目。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <returns>表示テキスト。プロパティや選択肢が削除されて何も一致しなくなった場合は、その説明。</returns>
	private static string FormatCustomProperty(CustomPropertyFilterItemObject filter, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		return customProperties.Find(filter.CustomPropertyId) is { } definition && CustomPropertySearch.Build(definition, filter.Operator, filter.Value) is not null
			? $"{definition.Name} {SearchConditionDisplayHelper.FormatCustomPropertyComparison(definition, filter.Operator, filter.Value, stringProvider)}"
			: stringProvider.GetString("FilterItem_CustomProperty_Unavailable");
	}

	/// <summary>
	/// フィルター項目に対応する短いカテゴリ名を取得します。
	/// </summary>
	/// <param name="filterItem">フィルター項目オブジェクト。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>カテゴリ名。</returns>
	public static string GetCategoryTitle(IFilterItemObject filterItem, IStringProvider stringProvider) {
		return filterItem switch {
			TagFilterItemObject or TagPresenceFilterItemObject => stringProvider.GetString("FilterCreator_Tag_ShortTitle"),
			FilePathFilterItemObject => stringProvider.GetString("FilterCreator_FilePath_ShortTitle"),
			MediaTypeFilterItemObject => stringProvider.GetString("FilterCreator_MediaType_ShortTitle"),
			RateFilterItemObject => stringProvider.GetString("FilterCreator_Rate_ShortTitle"),
			ResolutionFilterItemObject or OrientationFilterItemObject => stringProvider.GetString("FilterCreator_Resolution_ShortTitle"),
			DurationFilterItemObject => stringProvider.GetString("FilterCreator_Duration_ShortTitle"),
			LocationFilterItemObject => stringProvider.GetString("FilterCreator_Location_ShortTitle"),
			FolderGroupFilterItemObject => stringProvider.GetString("FilterCreator_FolderGroup_ShortTitle"),
			ExistsFilterItemObject or HealthStatusFilterItemObject => stringProvider.GetString("FilterCreator_Exists_ShortTitle"),
			FavoriteFilterItemObject => stringProvider.GetString("FilterCreator_Favorite_ShortTitle"),
			DateTimeFilterItemObject => stringProvider.GetString("FilterCreator_DateTime_ShortTitle"),
			FileSizeFilterItemObject => stringProvider.GetString("FilterCreator_FileSize_ShortTitle"),
			ExtensionFilterItemObject => stringProvider.GetString("FilterCreator_Extension_ShortTitle"),
			UsageCountFilterItemObject => stringProvider.GetString("FilterCreator_UsageCount_ShortTitle"),
			CameraFilterItemObject => stringProvider.GetString("FilterCreator_Camera_ShortTitle"),
			DescriptionFilterItemObject => stringProvider.GetString("FilterCreator_Description_ShortTitle"),
			CustomPropertyFilterItemObject => stringProvider.GetString("FilterCreator_CustomProperty_ShortTitle"),
			CloudOnlyFilterItemObject => stringProvider.GetString("FilterCreator_CloudOnly_ShortTitle"),
			_ => stringProvider.GetString("Filter_Header.Text")
		};
	}

	/// <summary>
	/// フィルター項目に対応する Segoe Fluent Icons グリフを取得します。
	/// </summary>
	/// <param name="filterItem">フィルター項目オブジェクト。</param>
	/// <returns>アイコングリフ文字列。</returns>
	public static string GetCategoryIconGlyph(IFilterItemObject filterItem) {
		return filterItem switch {
			TagFilterItemObject or TagPresenceFilterItemObject => "\uE8EC",
			FilePathFilterItemObject => "\uE71B",
			MediaTypeFilterItemObject => "\uE8B9",
			RateFilterItemObject => "\uE734",
			ResolutionFilterItemObject or OrientationFilterItemObject => "\uE740",
			DurationFilterItemObject => "\uE916",
			LocationFilterItemObject => "\uE707",
			FolderGroupFilterItemObject => "\uED41",
			ExistsFilterItemObject or HealthStatusFilterItemObject => "\uE9D5",
			FavoriteFilterItemObject => "\uEB51",
			DateTimeFilterItemObject => "\uE787",
			FileSizeFilterItemObject => "\uEDA2",
			ExtensionFilterItemObject => "\uE8A5",
			UsageCountFilterItemObject => "\uE9D2",
			CameraFilterItemObject => "\uE722",
			DescriptionFilterItemObject => "\uE8E4",
			CustomPropertyFilterItemObject => "\uE9E9",
			CloudOnlyFilterItemObject => "\uE753",
			_ => "\uE71C"
		};
	}

	/// <summary>
	/// フィルター項目一覧を簡潔な要約テキストにフォーマットします。
	/// </summary>
	/// <param name="items">フィルター項目一覧。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。名前を出すために使う。</param>
	/// <returns>要約テキスト。</returns>
	public static string FormatSummary(IReadOnlyList<IFilterItemObject> items, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		if (items.Count == 0) {
			return stringProvider.GetString("FilterManager_NoFilterItemsSummary");
		}

		var firstText = FormatDisplayText(items[0], stringProvider, customProperties);
		if (items.Count == 1) {
			return firstText;
		}

		return stringProvider.GetString("Common_TextAndMoreCountFormat", firstText, items.Count - 1);
	}

	/// <summary>
	/// フィルター項目一覧の全ルールを改行区切りのツールチップテキストにフォーマットします。
	/// </summary>
	/// <param name="items">フィルター項目一覧。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。名前を出すために使う。</param>
	/// <returns>詳細ツールチップテキスト。</returns>
	public static string FormatDetailTooltip(IReadOnlyList<IFilterItemObject> items, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		if (items.Count == 0) {
			return stringProvider.GetString("FilterManager_NoFilterItemsSummary");
		}

		return string.Join(Environment.NewLine, items.Select(item => $"• {FormatDisplayText(item, stringProvider, customProperties)}"));
	}
}