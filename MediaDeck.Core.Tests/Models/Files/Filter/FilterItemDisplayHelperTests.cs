using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

/// <summary>
/// <see cref="FilterItemDisplayHelper"/> のメディアタイプフィルターの表示に関するユニットテスト。
/// </summary>
public class FilterItemDisplayHelperTests {
	private readonly StubStringProvider _stringProvider = new();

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

		FilterItemDisplayHelper.FormatDisplayText(filter, this._stringProvider).ShouldBe(expectedKey);
	}

	/// <summary>
	/// 古い設定（IsVideo のみ）のフィルターも画像・動画として表示されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(true, "FilterItem_MediaType_Video")]
	[InlineData(false, "FilterItem_MediaType_Image")]
	public void FormatDisplayText_LegacyMediaTypeFilter_UsesImageOrVideoKey(bool isVideo, string expectedKey) {
		var filter = new MediaTypeFilterItemObject { IsVideo = isVideo };

		FilterItemDisplayHelper.FormatDisplayText(filter, this._stringProvider).ShouldBe(expectedKey);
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

		FilterItemDisplayHelper.FormatDisplayText(filter, new FormatStringProvider()).ShouldBe("FilterItem_Location_Range:35.681236,35.9,170,-170.5");
	}

	/// <summary>
	/// 値の一部しかない座標範囲フィルターは、不正なフィルターとして表示されることを検証します。
	/// </summary>
	[Fact]
	public void FormatDisplayText_IncompleteLocationRangeFilter_IsInvalid() {
		var filter = new LocationFilterItemObject { South = 35, North = 36 };

		FilterItemDisplayHelper.FormatDisplayText(filter, this._stringProvider).ShouldBe("FilterItem_Invalid");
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