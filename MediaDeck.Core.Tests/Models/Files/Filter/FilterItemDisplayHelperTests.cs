using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

/// <summary>
/// <see cref="FilterItemDisplayHelper"/> が作る、フィルターの表示テキストのユニットテスト。
/// </summary>
public class FilterItemDisplayHelperTests {
	private readonly StubStringProvider _stringProvider = new();
	private readonly CustomPropertiesManager _customProperties = TestCustomProperties.CreateManager();

	/// <summary>
	/// メディアタイプごとに対応するリソースキーの表示テキストになることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Image, "FilterItem_MediaType_Image")]
	[InlineData(MediaType.Video, "FilterItem_MediaType_Video")]
	[InlineData(MediaType.Pdf, "FilterItem_MediaType_Pdf")]
	[InlineData(MediaType.Archive, "FilterItem_MediaType_Archive")]
	[InlineData(MediaType.FolderGroup, "FilterItem_MediaType_FolderGroup")]
	public void FormatDisplayText_MediaTypeFilter_UsesKeyForMediaType(MediaType mediaType, string expectedKey) {
		var filter = new MediaTypeFilterItemObject { MediaType = mediaType };

		FilterItemDisplayHelper.FormatDisplayText(filter, this._stringProvider, this._customProperties).ShouldBe(expectedKey);
	}

	/// <summary>
	/// 古い設定（IsVideo のみ）のフィルターも画像・動画として表示されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(true, "FilterItem_MediaType_Video")]
	[InlineData(false, "FilterItem_MediaType_Image")]
	public void FormatDisplayText_LegacyMediaTypeFilter_UsesImageOrVideoKey(bool isVideo, string expectedKey) {
		var filter = new MediaTypeFilterItemObject { IsVideo = isVideo };

		FilterItemDisplayHelper.FormatDisplayText(filter, this._stringProvider, this._customProperties).ShouldBe(expectedKey);
	}

	/// <summary>
	/// 座標範囲フィルターが、南端・北端・西端・東端を地域設定にかかわらず小数点 <c>.</c> で表示することを検証します。
	/// </summary>
	[Theory]
	[InlineData("ja-JP")]
	[InlineData("de-DE")]
	public void FormatDisplayText_LocationRangeFilter_FormatsDegreesInvariant(string culture) {
		using var _ = new TestCultureScope(culture);
		var filter = new LocationFilterItemObject { South = 35.681236, North = 35.9, West = 170, East = -170.5 };

		FilterItemDisplayHelper.FormatDisplayText(filter, new FormatStringProvider(), this._customProperties).ShouldBe("FilterItem_Location_Range:35.681236,35.9,170,-170.5");
	}

	/// <summary>
	/// 値の一部しかない座標範囲フィルターは、不正なフィルターとして表示されることを検証します。
	/// </summary>
	[Fact]
	public void FormatDisplayText_IncompleteLocationRangeFilter_IsInvalid() {
		var filter = new LocationFilterItemObject { South = 35, North = 36 };

		FilterItemDisplayHelper.FormatDisplayText(filter, this._stringProvider, this._customProperties).ShouldBe("FilterItem_Invalid");
	}

	/// <summary>
	/// 範囲・期間・有無などの条件が、指定した内容に合う文言になることを検証します。
	/// </summary>
	[Theory]
	[MemberData(nameof(DisplayTexts), DisableDiscoveryEnumeration = true)]
	public void FormatDisplayText_UsesTextForCondition(IFilterItemObject filter, string expected) {
		using var _ = new TestCultureScope("en-US");

		FilterItemDisplayHelper.FormatDisplayText(filter, new FormatStringProvider(), this._customProperties).ShouldBe(expected);
	}

	/// <summary>
	/// フィルターと、表示される文言の組。
	/// </summary>
	public static TheoryData<IFilterItemObject, string> DisplayTexts {
		get {
			return new() {
				{ new FavoriteFilterItemObject { IsFavorite = true }, "FilterItem_Favorite_True" },
				{ new FavoriteFilterItemObject { IsFavorite = false }, "FilterItem_Favorite_False" },
				{ new DateTimeFilterItemObject { Target = DateTimeFilterTarget.TakenTime, Mode = DateTimeFilterMode.Within, Amount = 30, Unit = DateTimeFilterUnit.Day }, "FilterItem_DateTime_Within:SearchProperty_TakenTime,FilterItem_Period_Day:30" },
				{ new DateTimeFilterItemObject { Target = DateTimeFilterTarget.ModifiedTime, Mode = DateTimeFilterMode.Before, Amount = 1, Unit = DateTimeFilterUnit.Year }, "FilterItem_DateTime_Before:SearchProperty_ModifiedTime,FilterItem_Period_Year:1" },
				{ new DateTimeFilterItemObject { From = new(2026, 1, 2), To = new(2026, 3, 4) }, "FilterItem_DateTime_Range:SearchProperty_TakenTime,1/2/2026,3/4/2026" },
				{ new DateTimeFilterItemObject { From = new(2026, 1, 2) }, "FilterItem_DateTime_From:SearchProperty_TakenTime,1/2/2026" },
				{ new DateTimeFilterItemObject { To = new(2026, 3, 4) }, "FilterItem_DateTime_To:SearchProperty_TakenTime,3/4/2026" },
				{ new DateTimeFilterItemObject(), "FilterItem_Invalid" },
				{ new DateTimeFilterItemObject { Target = DateTimeFilterTarget.LastViewedTime, Mode = DateTimeFilterMode.HasNoValue }, "FilterItem_DateTime_HasNoValue:SearchProperty_LastViewedTime" },
				{ new UsageCountFilterItemObject { Max = 0 }, "FilterItem_UsageCount_Zero" },
				{ new UsageCountFilterItemObject { Min = 3, Max = 3 }, "FilterItem_UsageCount_Equal:3" },
				{ new UsageCountFilterItemObject { Min = 1000 }, "FilterItem_UsageCount_Min:1,000" },
				{ new ExtensionFilterItemObject { Extensions = { "jpg", "png" }, SearchType = SearchTypeInclude.Exclude }, "FilterItem_Extension_Exclude:jpg, png" },
				{ new CameraFilterItemObject { Target = CameraFilterTarget.Lens, Text = "FE", SearchType = SearchTypeInclude.Include }, "FilterItem_Lens_Include:FE" },
				{ new DescriptionFilterItemObject { Text = "海", SearchType = SearchTypeInclude.Exclude }, "FilterItem_Description_Exclude:海" },
				{ new DescriptionFilterItemObject { SearchType = SearchTypeInclude.Exclude }, "FilterItem_Description_HasNoValue" },
				{ new CustomPropertyFilterItemObject { CustomPropertyId = 1, Value = "a" }, "FilterItem_CustomProperty_Unavailable" },
				{ new TagPresenceFilterItemObject { HasTags = false }, "FilterItem_TagPresence_False" },
				{ new OrientationFilterItemObject { Orientation = MediaOrientation.Portrait }, "FilterItem_Orientation_Portrait" },
				{ new HealthStatusFilterItemObject { Status = FileHealthStatus.ReadError }, "FilterItem_HealthStatus_ReadError" },
				{ new HealthStatusFilterItemObject { Status = FileHealthStatus.NotRead }, "FilterItem_HealthStatus_NotRead" },
				{ new CloudOnlyFilterItemObject { IsCloudOnly = true }, "FilterItem_CloudOnly_True" },
				{ new CloudOnlyFilterItemObject { IsCloudOnly = false }, "FilterItem_CloudOnly_False" },
			};
		}
	}

	/// <summary>
	/// キーと引数をそのまま並べて返す文字列リソースプロバイダー。
	/// </summary>
	private sealed class FormatStringProvider : IStringProvider {
		/// <inheritdoc />
		public string GetString(string key) {
			return key;
		}

		/// <inheritdoc />
		public string GetString(string key, params object?[] args) {
			return $"{key}:{string.Join(",", args)}";
		}

		/// <inheritdoc />
		public string GetPluralString(string baseKey, long count, params object?[] args) {
			return $"{baseKey}:{count}";
		}
	}
}