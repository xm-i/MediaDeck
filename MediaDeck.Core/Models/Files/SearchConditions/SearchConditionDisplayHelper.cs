using System.Globalization;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Maps;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索条件を、検索欄のトークンやサジェストに表示する人向けの文言に変換するヘルパークラス。
/// </summary>
/// <remarks>
/// <see cref="ISearchCondition.DisplayText"/> は保存・ログ用の内部表記のため、画面表示にはこちらを使う。
/// </remarks>
public static class SearchConditionDisplayHelper {
	/// <summary>
	/// 検索条件の表示情報を生成します。
	/// </summary>
	/// <param name="condition">検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	public static SearchConditionDisplay Format(ISearchCondition condition, IStringProvider stringProvider) {
		return condition switch {
			WordSearchCondition word => FormatWord(word, stringProvider),
			TagSearchCondition tag => FormatTag(tag, stringProvider),
			FolderSearchCondition folder => FormatFolder(folder, stringProvider),
			AlbumSearchCondition album => FormatAlbum(album, stringProvider),
			AddressSearchCondition address => FormatAddress(address, stringProvider),
			GeoBoundsSearchCondition bounds => FormatGeoBounds(bounds, stringProvider),
			CalendarPeriodSearchCondition period => FormatCalendarPeriod(period, stringProvider),
			PropertySearchCondition property => FormatProperty(property, stringProvider),
			CustomPropertySearchCondition customProperty => FormatCustomProperty(customProperty, stringProvider),
			MetadataSearchCondition metadata => FormatMetadata(metadata, stringProvider),
			_ => new(SearchConditionKind.Other, string.Empty, condition.DisplayText, condition.DisplayText, string.Empty, false),
		};
	}

	/// <summary>
	/// 単語検索条件の表示情報を生成します。
	/// </summary>
	/// <param name="word">単語検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatWord(WordSearchCondition word, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_Word");
		return new(SearchConditionKind.Word, kind, word.Word, Join(stringProvider, kind, word.Word), string.Empty, false);
	}

	/// <summary>
	/// タグ検索条件の表示情報を生成します。
	/// </summary>
	/// <param name="tag">タグ検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatTag(TagSearchCondition tag, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_Tag");
		var name = tag.TagName ?? $"#{tag.TagId}";
		// サジェストで別名・読みに一致した場合は、その一致理由を補足に出す（確定後のトークンには出さない）
		var detail = tag.RepresentativeText is { Length: > 0 } rep && rep != name
			? stringProvider.GetString("SearchToken_TagMatchedFormat", rep)
			: string.Empty;
		return new(SearchConditionKind.Tag, kind, name, Join(stringProvider, kind, name), detail, false);
	}

	/// <summary>
	/// フォルダ検索条件の表示情報を生成します。値はフォルダ名だけにし、フルパスはツールチップに出します。
	/// </summary>
	/// <param name="folder">フォルダ検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatFolder(FolderSearchCondition folder, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_Folder");
		var toolTip = Join(stringProvider, kind, folder.FolderPath);
		if (folder.IncludeSubDirectories) {
			toolTip = stringProvider.GetString("SearchToken_IncludeSubFoldersFormat", toolTip);
		}
		return new(SearchConditionKind.Folder, kind, GetLastSegment(folder.FolderPath), toolTip, GetParent(folder.FolderPath) ?? string.Empty, folder.IncludeSubDirectories);
	}

	/// <summary>
	/// アルバム検索条件の表示情報を生成します。値はアルバム名だけにし、パス全体はツールチップに出します。
	/// </summary>
	/// <param name="album">アルバム検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatAlbum(AlbumSearchCondition album, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_Album");
		var toolTip = Join(stringProvider, kind, album.AlbumPath);
		if (album.IncludeSubAlbums) {
			toolTip = stringProvider.GetString("SearchToken_IncludeSubAlbumsFormat", toolTip);
		}
		return new(SearchConditionKind.Album, kind, GetLastSegment(album.AlbumPath), toolTip, GetParent(album.AlbumPath) ?? string.Empty, album.IncludeSubAlbums);
	}

	/// <summary>
	/// 場所（住所）検索条件の表示情報を生成します。
	/// </summary>
	/// <param name="address">場所検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatAddress(AddressSearchCondition address, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_Address");
		var name = GetAddressDisplayName(address.Address, stringProvider);
		var parentParts = new List<string>();
		var current = address.Address.Parent;
		while (current is { Type: not null } && current.Name is not null) {
			parentParts.Add(current.Name);
			current = current.Parent;
		}
		parentParts.Reverse();
		var detail = string.Join(" / ", parentParts);
		var fullPath = detail.Length > 0 ? $"{detail} / {name}" : name;
		var toolTip = Join(stringProvider, kind, fullPath);
		if (address.IncludeSubDirectories) {
			toolTip = stringProvider.GetString("SearchToken_IncludeSubAreasFormat", toolTip);
		}
		return new(SearchConditionKind.Address, kind, name, toolTip, detail, address.IncludeSubDirectories);
	}

	/// <summary>
	/// 場所の表示名を取得します。住所が未取得・取得不可の座標をまとめた要素（名前なし）は、表示言語の文言にします。
	/// </summary>
	/// <param name="address">場所。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示名。</returns>
	private static string GetAddressDisplayName(Address address, IStringProvider stringProvider) {
		if (address.Name is { } name) {
			return name;
		}
		if (address.IsYet) {
			return stringProvider.GetString("SearchToken_Address_NotAcquired");
		}
		return address.IsFailure ? stringProvider.GetString("SearchToken_Address_Unavailable") : string.Empty;
	}

	/// <summary>
	/// 地図の範囲の検索条件の表示情報を生成します。値は範囲の中心の緯度・経度にし、四隅はツールチップに出します。
	/// </summary>
	/// <param name="bounds">地図の範囲の検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatGeoBounds(GeoBoundsSearchCondition bounds, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_GeoBounds");
		var west = GeoBoundsSearchCondition.NormalizeLongitude(bounds.West);
		var width = bounds.East - bounds.West;
		if (width < 0) {
			width += 360;
		}
		var centerLatitude = (bounds.North + bounds.South) / 2;
		var centerLongitude = GeoBoundsSearchCondition.NormalizeLongitude(west + (Math.Min(width, 360) / 2));
		var value = string.Create(CultureInfo.InvariantCulture, $"{centerLatitude:0.###}, {centerLongitude:0.###}");
		// 座標の数値は表示言語にかかわらず小数点を「.」にし、方位の文字だけをリソースで切り替える
		var range = stringProvider.GetString(
			"SearchToken_GeoBoundsRangeFormat",
			FormatCoordinate(bounds.North),
			FormatCoordinate(bounds.South),
			FormatCoordinate(bounds.West),
			FormatCoordinate(bounds.East));
		return new(SearchConditionKind.GeoBounds, kind, value, stringProvider.FormatParenthesized(Join(stringProvider, kind, value), range), string.Empty, false);
	}

	/// <summary>
	/// カレンダーで選んだ期間の検索条件の表示情報を生成します。種類の名前は、日付の基準（撮影日時など）にします。
	/// </summary>
	/// <param name="condition">カレンダーの期間の検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatCalendarPeriod(CalendarPeriodSearchCondition condition, IStringProvider stringProvider) {
		var kind = GetPropertyDisplayName(condition.Basis.ToString(), stringProvider);
		var value = condition.GetPeriod() is { } period
			? CalendarPeriodFormatter.Format(period, stringProvider)
			: stringProvider.GetString("SearchToken_CalendarPeriodNone");
		return new(SearchConditionKind.CalendarPeriod, kind, value, Join(stringProvider, kind, value), string.Empty, false);
	}

	/// <summary>
	/// 地図の範囲の境界の座標を、表示言語にかかわらず小数点を「.」にした文字列にします。
	/// </summary>
	/// <param name="value">緯度または経度。</param>
	/// <returns>表示用の文字列。</returns>
	private static string FormatCoordinate(double value) {
		return value.ToString("0.####", CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// <see cref="MediaItemPropertyCatalog"/> のプロパティ名を、画面表示用の名前に変換します。
	/// </summary>
	/// <param name="propertyName">プロパティ名（例: <c>Rate</c>）。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示名。リソースが無い場合はプロパティ名をそのまま返す。</returns>
	public static string GetPropertyDisplayName(string propertyName, IStringProvider stringProvider) {
		var key = $"SearchProperty_{propertyName}";
		var name = stringProvider.GetString(key);
		return string.IsNullOrEmpty(name) || name == key ? propertyName : name;
	}

	/// <summary>
	/// 列挙型プロパティの値を、画面表示用の名前に変換します。
	/// </summary>
	/// <param name="enumType">列挙型。</param>
	/// <param name="valueName">列挙値の文字列表現。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示名。リソースが無い場合は値名をそのまま返す。</returns>
	public static string GetEnumValueDisplayName(Type enumType, string valueName, IStringProvider stringProvider) {
		var key = $"SearchEnum_{enumType.Name}_{valueName}";
		var name = stringProvider.GetString(key);
		return string.IsNullOrEmpty(name) || name == key ? valueName : name;
	}

	/// <summary>
	/// 真偽値のプロパティの値を、画面表示用の名前（はい・いいえ）に変換します。
	/// </summary>
	/// <param name="value">値。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示名。</returns>
	public static string GetBooleanValueDisplayName(bool value, IStringProvider stringProvider) {
		return stringProvider.GetString(value ? "SearchToken_True" : "SearchToken_False");
	}

	/// <summary>
	/// プロパティ検索条件の表示情報を生成します。種類名にプロパティ名、値に「≥ 3」のような比較を入れます。
	/// </summary>
	/// <param name="property">プロパティ検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatProperty(PropertySearchCondition property, IStringProvider stringProvider) {
		var name = GetPropertyDisplayName(property.PropertyName, stringProvider);
		if (!property.IsConfigured) {
			// サジェストに出す未確定のスタブ: 「プロパティ」＋プロパティ名
			var kind = stringProvider.GetString("SearchToken_Kind_Property");
			return new(SearchConditionKind.Property, kind, name, Join(stringProvider, kind, name), string.Empty, false);
		}
		var descriptor = MediaItemPropertyCatalog.Find(property.PropertyName);
		var value = FormatPropertyValue(property, descriptor, stringProvider);
		var comparison = property.Operator == SearchTypeComparison.Contains
			? stringProvider.GetString("SearchToken_ContainsFormat", value)
			: $"{OperatorToSymbol(property.Operator)} {value}";
		return new(SearchConditionKind.Property, name, comparison, $"{name} {comparison}", string.Empty, false);
	}

	/// <summary>
	/// カスタムプロパティ検索条件の表示情報を生成します。
	/// </summary>
	/// <param name="condition">カスタムプロパティ検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatCustomProperty(CustomPropertySearchCondition condition, IStringProvider stringProvider) {
		var definition = condition.FindDefinition();
		var name = definition?.Name ?? $"#{condition.CustomPropertyId}";
		if (!condition.IsConfigured) {
			// サジェストに出す未確定のスタブ: 「カスタム」＋プロパティ名。作り付けのプロパティと同じ名前でも見分けられる
			var kind = stringProvider.GetString("SearchToken_Kind_CustomProperty");
			return new(SearchConditionKind.CustomProperty, kind, name, Join(stringProvider, kind, name), string.Empty, false);
		}
		var comparison = FormatCustomPropertyComparison(definition, condition.Operator, condition.Value, stringProvider);
		return new(SearchConditionKind.CustomProperty, name, comparison, $"{name} {comparison}", string.Empty, false);
	}

	/// <summary>
	/// カスタムプロパティの演算子と比べる値の表示文字列を生成します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定。削除されている場合は <see langword="null"/>。</param>
	/// <param name="searchOperator">演算子。</param>
	/// <param name="storedValue">保存した文字の比べる値。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示文字列。</returns>
	internal static string FormatCustomPropertyComparison(CustomPropertyDefinition? definition, CustomPropertySearchOperator searchOperator, string storedValue, IStringProvider stringProvider) {
		var value = definition is not null && CustomPropertySearch.Deserialize(definition, storedValue) is { } parsed
			? CustomPropertyValueText.Format(definition, parsed, stringProvider)
			: storedValue;
		return searchOperator switch {
			CustomPropertySearchOperator.HasValue => stringProvider.GetString("SearchToken_HasValue"),
			CustomPropertySearchOperator.HasNoValue => stringProvider.GetString("SearchToken_HasNoValue"),
			CustomPropertySearchOperator.Contains => stringProvider.GetString("SearchToken_ContainsFormat", value),
			CustomPropertySearchOperator.GreaterThan => $"> {value}",
			CustomPropertySearchOperator.GreaterThanOrEqual => $"≥ {value}",
			CustomPropertySearchOperator.LessThanOrEqual => $"≤ {value}",
			CustomPropertySearchOperator.LessThan => $"< {value}",
			_ => $"= {value}",
		};
	}

	/// <summary>
	/// メタデータ検索条件の表示情報を生成します。
	/// </summary>
	/// <param name="metadata">メタデータ検索条件。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示情報。</returns>
	private static SearchConditionDisplay FormatMetadata(MetadataSearchCondition metadata, IStringProvider stringProvider) {
		var kind = stringProvider.GetString("SearchToken_Kind_Metadata");
		if (!metadata.IsConfigured) {
			var stubValue = stringProvider.GetString("SearchToken_MetadataStubValue");
			return new(SearchConditionKind.Metadata, kind, stubValue, Join(stringProvider, kind, stubValue), string.Empty, false);
		}
		var name = string.IsNullOrWhiteSpace(metadata.Key)
			? stringProvider.GetString("SearchToken_MetadataAnyKey")
			: MetadataKeyDisplayHelper.GetDisplayName(metadata.Key.Trim(), stringProvider);
		var descriptor = MetadataKeyCatalog.GetDescriptor(metadata.Key);
		var displayValue = descriptor.ValueKind == MetadataValueKind.DateTime
			&& MetadataValueParser.TryParseDate(metadata.Value) is { } date
			? FormatDateValue(metadata.Value, date)
			: metadata.Value;
		var comparison = metadata.Operator == SearchTypeComparison.Contains
			? stringProvider.GetString("SearchToken_ContainsFormat", displayValue)
			: $"{OperatorToSymbol(metadata.Operator)} {displayValue}";
		return new(SearchConditionKind.Metadata, name, comparison, Join(stringProvider, kind, $"{name} {comparison}"), string.Empty, false);
	}

	/// <summary>
	/// プロパティ検索条件の値を、型に応じた表示用の文字列に変換します。
	/// </summary>
	/// <param name="property">プロパティ検索条件。</param>
	/// <param name="descriptor">対象プロパティの記述子。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示用の値。解釈できない場合は入力値のまま。</returns>
	private static string FormatPropertyValue(PropertySearchCondition property, MediaItemPropertyDescriptor? descriptor, IStringProvider stringProvider) {
		var raw = property.Value;
		switch (descriptor?.InputKind) {
			case MediaItemPropertyInputKind.DateTime when DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date):
				return FormatDateValue(raw, date);
			case MediaItemPropertyInputKind.FileSize when FileSizeText.TryParse(raw, out var size):
				return StringUtility.LongToFileSize(size);
			case MediaItemPropertyInputKind.Duration when DurationText.TryParse(raw, out var seconds):
				return DurationText.Format(seconds);
			case MediaItemPropertyInputKind.Boolean when bool.TryParse(raw, out var flag):
				return GetBooleanValueDisplayName(flag, stringProvider);
		}
		if (descriptor?.ValueType.IsEnum == true) {
			return GetEnumValueDisplayName(descriptor.ValueType, raw, stringProvider);
		}
		return raw;
	}

	/// <summary>
	/// 日時文字列に時刻が含まれている場合は日時（<c>G</c>）、日付のみの場合は日付（<c>d</c>）の書式で整形します。
	/// </summary>
	/// <param name="raw">元の条件文字列。</param>
	/// <param name="date">解析済みの日時。</param>
	/// <returns>表示用の文字列。</returns>
	private static string FormatDateValue(string raw, DateTime date) {
		return SearchDateRange.TryGetDay(raw, date, out _, out _) || DetailSearchConditionFactory.IsDateOnlyText(raw)
			? date.ToString("d", CultureInfo.CurrentCulture)
			: date.ToString("G", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 比較演算子を表示用の記号に変換します。
	/// </summary>
	/// <param name="op">比較演算子。</param>
	/// <returns>記号。</returns>
	private static string OperatorToSymbol(SearchTypeComparison op) {
		return op switch {
			SearchTypeComparison.GreaterThan => ">",
			SearchTypeComparison.GreaterThanOrEqual => "≥",
			SearchTypeComparison.Equal => "=",
			SearchTypeComparison.LessThanOrEqual => "≤",
			SearchTypeComparison.LessThan => "<",
			_ => "?",
		};
	}

	/// <summary>
	/// 「種類: 値」形式のツールチップ文言を生成します。
	/// </summary>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="kind">種類名。</param>
	/// <param name="value">値。</param>
	/// <returns>ツールチップ文言。</returns>
	private static string Join(IStringProvider stringProvider, string kind, string value) {
		return stringProvider.GetString("SearchToken_ToolTipFormat", kind, value);
	}

	/// <summary>
	/// パスの末尾の要素（フォルダ名・アルバム名）を取得します。ドライブ直下などで取れない場合はパス全体を返します。
	/// </summary>
	/// <param name="path">フォルダパスまたはアルバムパス。</param>
	/// <returns>末尾の要素。</returns>
	internal static string GetLastSegment(string path) {
		var trimmed = path.TrimEnd('\\', '/');
		var index = trimmed.LastIndexOfAny(['\\', '/']);
		var last = index >= 0 ? trimmed[(index + 1)..] : trimmed;
		return last.Length == 0 || last.EndsWith(':') ? path : last;
	}

	/// <summary>
	/// パスの親（末尾の要素を除いた部分）を取得します。
	/// </summary>
	/// <param name="path">フォルダパスまたはアルバムパス。</param>
	/// <returns>親のパス。親が無い場合は <c>null</c>。</returns>
	internal static string? GetParent(string path) {
		var trimmed = path.TrimEnd('\\', '/');
		var index = trimmed.LastIndexOfAny(['\\', '/']);
		if (index <= 0) {
			return null;
		}
		var parent = trimmed[..index];
		// "C:" のようなドライブだけになる場合は区切り文字を残す
		return parent.EndsWith(':') ? trimmed[..(index + 1)] : parent;
	}
}