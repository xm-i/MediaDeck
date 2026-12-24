using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter.FilterItemObjects;

/// <summary>
///     全FilterItemObjectのDisplayNameおよびプロパティのテストクラスです。
/// </summary>
public class FilterItemObjectTests {
	// ─── ExistsFilterItemObject ───

	[Theory]
	[InlineData(true, "File exists")]
	[InlineData(false, "File does not exist")]
	public void ExistsFilterItemObject_DisplayName_ReflectsExists(bool exists, string expected) {
		var obj = new ExistsFilterItemObject { Exists = exists };
		obj.DisplayName.ShouldBe(expected);
	}

	// ─── MediaTypeFilterItemObject ───

	[Theory]
	[InlineData(MediaType.Image, "Image file")]
	[InlineData(MediaType.Video, "Video file")]
	[InlineData(MediaType.Pdf, "PDF file")]
	[InlineData(MediaType.Archive, "Archive file")]
	[InlineData(MediaType.FolderGroup, "Folder group")]
	public void MediaTypeFilterItemObject_DisplayName_ReflectsMediaType(MediaType mediaType, string expected) {
		var obj = new MediaTypeFilterItemObject { MediaType = mediaType };
		obj.DisplayName.ShouldBe(expected);
	}

	/// <summary>
	/// 何も指定しない場合は画像として扱われることを検証します。
	/// </summary>
	[Fact]
	public void MediaTypeFilterItemObject_Default_IsImage() {
		var obj = new MediaTypeFilterItemObject();
		obj.MediaType.ShouldBe(MediaType.Image);
		obj.IsVideo.ShouldBe(false);
	}

	/// <summary>
	/// 古い設定の IsVideo だけが指定された場合に、メディアタイプへ読み替えられることを検証します。
	/// </summary>
	[Theory]
	[InlineData(true, MediaType.Video)]
	[InlineData(false, MediaType.Image)]
	public void MediaTypeFilterItemObject_LegacyIsVideo_MapsToMediaType(bool isVideo, MediaType expected) {
		var obj = new MediaTypeFilterItemObject { IsVideo = isVideo };
		obj.MediaType.ShouldBe(expected);
	}

	/// <summary>
	/// MediaType が指定されていれば、設定の順番によらず IsVideo より優先されることを検証します。
	/// </summary>
	[Fact]
	public void MediaTypeFilterItemObject_MediaType_TakesPrecedenceOverLegacyIsVideo() {
		var mediaTypeFirst = new MediaTypeFilterItemObject { MediaType = MediaType.Pdf, IsVideo = true };
		mediaTypeFirst.MediaType.ShouldBe(MediaType.Pdf);

		var isVideoFirst = new MediaTypeFilterItemObject { IsVideo = true, MediaType = MediaType.Archive };
		isVideoFirst.MediaType.ShouldBe(MediaType.Archive);
	}

	/// <summary>
	/// IsVideo は画像・動画のときだけ値を持ち、以前の版でも読める形で保存されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Image, false)]
	[InlineData(MediaType.Video, true)]
	[InlineData(MediaType.Pdf, null)]
	[InlineData(MediaType.Archive, null)]
	[InlineData(MediaType.FolderGroup, null)]
	public void MediaTypeFilterItemObject_IsVideo_ReflectsMediaType(MediaType mediaType, bool? expected) {
		var obj = new MediaTypeFilterItemObject { MediaType = mediaType };
		obj.IsVideo.ShouldBe(expected);
	}

	// ─── FolderGroupFilterItemObject ───

	[Theory]
	[InlineData(SearchTypeInclude.Include, "Include files in folder group")]
	[InlineData(SearchTypeInclude.Exclude, "Exclude files in folder group")]
	public void FolderGroupFilterItemObject_DisplayName_ReflectsSearchType(SearchTypeInclude searchType, string expected) {
		var obj = new FolderGroupFilterItemObject { SearchType = searchType };
		obj.DisplayName.ShouldBe(expected);
	}

	// ─── RateFilterItemObject ───

	[Fact]
	public void RateFilterItemObject_DisplayName_ContainsRateAndComparison() {
		var obj = new RateFilterItemObject { Rate = 3, SearchType = SearchTypeComparison.GreaterThanOrEqual };
		obj.DisplayName.ShouldBe("Rating is 3 greater than or equal to");
	}

	[Fact]
	public void RateFilterItemObject_DisplayName_Equal() {
		var obj = new RateFilterItemObject { Rate = 5, SearchType = SearchTypeComparison.Equal };
		obj.DisplayName.ShouldBe("Rating is 5 equal to");
	}

	// ─── FilePathFilterItemObject ───

	[Fact]
	public void FilePathFilterItemObject_DisplayName_Include() {
		var obj = new FilePathFilterItemObject { Text = "photo", SearchType = SearchTypeInclude.Include };
		obj.DisplayName.ShouldContain("photo");
		obj.DisplayName.ShouldContain("includes");
	}

	[Fact]
	public void FilePathFilterItemObject_DisplayName_Exclude() {
		var obj = new FilePathFilterItemObject { Text = "tmp", SearchType = SearchTypeInclude.Exclude };
		obj.DisplayName.ShouldContain("does not include");
	}

	[Fact]
	public void FilePathFilterItemObject_Text_ThrowsWhenNotInitialized() {
		var obj = new FilePathFilterItemObject();
		Should.Throw<InvalidOperationException>(() => _ = obj.Text);
	}

	// ─── TagFilterItemObject ───

	[Fact]
	public void TagFilterItemObject_DisplayName_Include() {
		var obj = new TagFilterItemObject { TagName = "風景", SearchType = SearchTypeInclude.Include };
		obj.DisplayName.ShouldBe("風景 tag included");
	}

	[Fact]
	public void TagFilterItemObject_DisplayName_Exclude() {
		var obj = new TagFilterItemObject { TagName = "風景", SearchType = SearchTypeInclude.Exclude };
		obj.DisplayName.ShouldBe("風景 tag not included");
	}

	[Fact]
	public void TagFilterItemObject_TagName_ThrowsWhenNotInitialized() {
		var obj = new TagFilterItemObject();
		Should.Throw<InvalidOperationException>(() => _ = obj.TagName);
	}

	// ─── LocationFilterItemObject ───

	[Fact]
	public void LocationFilterItemObject_DisplayName_WithText() {
		var obj = new LocationFilterItemObject { Text = "Tokyo" };
		obj.DisplayName.ShouldBe("Includes Tokyo in place name");
	}

	[Fact]
	public void LocationFilterItemObject_DisplayName_ContainsTrue() {
		var obj = new LocationFilterItemObject { Contains = true };
		obj.DisplayName.ShouldBe("Contains coordinate information");
	}

	[Fact]
	public void LocationFilterItemObject_DisplayName_ContainsFalse() {
		var obj = new LocationFilterItemObject { Contains = false };
		obj.DisplayName.ShouldBe("Does not contain coordinate information");
	}

	[Fact]
	public void LocationFilterItemObject_DisplayName_Range() {
		var obj = new LocationFilterItemObject { South = 35.5, North = 35.9, West = 139.5, East = 139.9 };
		obj.DisplayName.ShouldBe("Latitude 35.5 to 35.9, longitude 139.5 to 139.9");
	}

	[Fact]
	public void LocationFilterItemObject_DisplayName_IncompleteRange_IsError() {
		var obj = new LocationFilterItemObject { South = 35.5, North = 35.9, West = 139.5 };
		obj.DisplayName.ShouldBe("Error");
	}

	[Fact]
	public void LocationFilterItemObject_TryGetRange_SwapsSouthAndNorth() {
		var obj = new LocationFilterItemObject { South = 36, North = 35, West = 170, East = -170 };

		obj.TryGetRange(out var south, out var north, out var west, out var east).ShouldBeTrue();

		south.ShouldBe(35);
		north.ShouldBe(36);
		// 西端・東端は 180 度の線をまたぐ範囲を表すため入れ替えない
		west.ShouldBe(170);
		east.ShouldBe(-170);
	}

	[Fact]
	public void LocationFilterItemObject_TryGetRange_ReturnsFalseWhenIncomplete() {
		new LocationFilterItemObject { Contains = true }.TryGetRange(out _, out _, out _, out _).ShouldBeFalse();
	}

	// ─── ResolutionFilterItemObject ───

	[Fact]
	public void ResolutionFilterItemObject_DisplayName_Width() {
		var obj = new ResolutionFilterItemObject { Width = 1920, SearchType = SearchTypeComparison.GreaterThanOrEqual };
		obj.DisplayName.ShouldBe("Width is 1920 greater than or equal to");
	}

	[Fact]
	public void ResolutionFilterItemObject_DisplayName_Height() {
		var obj = new ResolutionFilterItemObject { Height = 1080, SearchType = SearchTypeComparison.LessThan };
		obj.DisplayName.ShouldBe("Height is 1080 less than");
	}

	[Fact]
	public void ResolutionFilterItemObject_DisplayName_NoValue_Throws() {
		var obj = new ResolutionFilterItemObject { SearchType = SearchTypeComparison.Equal };
		Should.Throw<InvalidOperationException>(() => _ = obj.DisplayName);
	}

	// ─── DurationFilterItemObject ───

	/// <summary>
	/// 最小・最大の両方を指定した場合の DisplayName を検証します。
	/// </summary>
	[Fact]
	public void DurationFilterItemObject_DisplayName_Range() {
		var obj = new DurationFilterItemObject { MinSeconds = 60, MaxSeconds = 600 };
		obj.DisplayName.ShouldBe("Duration is 1:00 to 10:00");
	}

	/// <summary>
	/// 最小値のみ指定した場合の DisplayName を検証します。
	/// </summary>
	[Fact]
	public void DurationFilterItemObject_DisplayName_MinOnly() {
		var obj = new DurationFilterItemObject { MinSeconds = 1800 };
		obj.DisplayName.ShouldBe("Duration is 30:00 or longer");
	}

	/// <summary>
	/// 最大値のみ指定した場合の DisplayName を検証します。
	/// </summary>
	[Fact]
	public void DurationFilterItemObject_DisplayName_MaxOnly() {
		var obj = new DurationFilterItemObject { MaxSeconds = 45 };
		obj.DisplayName.ShouldBe("Duration is 0:45 or shorter");
	}

	/// <summary>
	/// 最小・最大の両方が null の場合に InvalidOperationException をスローすることを検証します。
	/// </summary>
	[Fact]
	public void DurationFilterItemObject_DisplayName_NoValue_Throws() {
		var obj = new DurationFilterItemObject();
		Should.Throw<InvalidOperationException>(() => _ = obj.DisplayName);
	}
}