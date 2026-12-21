using MediaDeck.Composition.Enum;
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
}