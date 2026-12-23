using System.Globalization;
using MediaDeck.MediaItemTypes.Video.Utils;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="VideoMetadataFormatter"/> の単体テスト。
/// </summary>
public sealed class VideoMetadataFormatterTests {
	/// <summary>
	/// ISO 6709 形式の位置文字列を、高度ありで解析できることを検証します。
	/// </summary>
	[Fact]
	public void ParseIso6709_WithAltitude_ShouldReturnCoordinate() {
		var result = VideoMetadataFormatter.ParseIso6709("+35.6586+139.7454+040.000/");

		result.ShouldNotBeNull();
		result.Value.Latitude.ShouldBe(35.6586);
		result.Value.Longitude.ShouldBe(139.7454);
		result.Value.Altitude.ShouldBe(40);
	}

	/// <summary>
	/// 高度なし・南西・整数表記・末尾のスラッシュなしでも解析できることを検証します。
	/// </summary>
	[Fact]
	public void ParseIso6709_WithoutAltitude_ShouldReturnCoordinate() {
		var result = VideoMetadataFormatter.ParseIso6709("-33.8688-070");

		result.ShouldNotBeNull();
		result.Value.Latitude.ShouldBe(-33.8688);
		result.Value.Longitude.ShouldBe(-70);
		result.Value.Altitude.ShouldBeNull();
	}

	/// <summary>
	/// 小数点がカンマのカルチャ（ドイツ語）でも、"." を小数点として解析することを検証します。
	/// </summary>
	[Fact]
	public void ParseIso6709_UnderCommaDecimalCulture_ShouldParseInvariant() {
		var original = CultureInfo.CurrentCulture;
		try {
			CultureInfo.CurrentCulture = new CultureInfo("de-DE");

			var result = VideoMetadataFormatter.ParseIso6709("+35.5+139.25/");

			result.ShouldNotBeNull();
			result.Value.Latitude.ShouldBe(35.5);
			result.Value.Longitude.ShouldBe(139.25);
		} finally {
			CultureInfo.CurrentCulture = original;
		}
	}

	/// <summary>
	/// 形式が不正、または範囲外の位置文字列は null になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("abc")]
	[InlineData("+95.0+139.0/")]
	[InlineData("+35.0+190.0/")]
	public void ParseIso6709_WhenInvalid_ShouldReturnNull(string? value) {
		VideoMetadataFormatter.ParseIso6709(value).ShouldBeNull();
	}

	/// <summary>
	/// ffprobe のタグ名に "TAG:" の接頭辞があってもなくても位置情報を見つけられ、先に渡したタグが優先されることを検証します。
	/// </summary>
	[Fact]
	public void FindLocation_ShouldMatchTagNamesWithOrWithoutPrefix() {
		var streamTags = new Dictionary<string, string> { ["encoder"] = "x" };
		var formatTags = new Dictionary<string, string> { ["com.apple.quicktime.location.ISO6709"] = "+10.0+20.0/" };
		var prefixedTags = new Dictionary<string, string> { ["TAG:location"] = "+30.0+40.0/" };

		VideoMetadataFormatter.FindLocation(streamTags, formatTags)!.Value.Latitude.ShouldBe(10);
		VideoMetadataFormatter.FindLocation(null, prefixedTags)!.Value.Longitude.ShouldBe(40);
		VideoMetadataFormatter.FindLocation(prefixedTags, formatTags)!.Value.Latitude.ShouldBe(30);
		VideoMetadataFormatter.FindLocation(streamTags, null).ShouldBeNull();
	}

	/// <summary>
	/// 24 時間以上の再生時間でも時が 0 に戻らないことを検証します。
	/// </summary>
	[Fact]
	public void FormatDuration_ShouldNotWrapAt24Hours() {
		VideoMetadataFormatter.FormatDuration(new TimeSpan(0, 1, 2, 3, 45)).ShouldBe("01:02:03.045");
		VideoMetadataFormatter.FormatDuration(new TimeSpan(1, 2, 3, 4, 500)).ShouldBe("26:03:04.500");
	}

	/// <summary>
	/// 90 度・270 度の回転情報を持つ動画だけ、幅と高さが入れ替わることを検証します（#382）。
	/// </summary>
	/// <param name="rotation">回転角度</param>
	/// <param name="expectedWidth">表示したときの幅</param>
	/// <param name="expectedHeight">表示したときの高さ</param>
	[Theory]
	[InlineData(null, 1920, 1080)]
	[InlineData(0, 1920, 1080)]
	[InlineData(90, 1080, 1920)]
	[InlineData(-90, 1080, 1920)]
	[InlineData(180, 1920, 1080)]
	[InlineData(-180, 1920, 1080)]
	[InlineData(270, 1080, 1920)]
	public void GetDisplaySize_SwapsSizeForSidewaysRotation(int? rotation, int expectedWidth, int expectedHeight) {
		VideoMetadataFormatter.GetDisplaySize(1920, 1080, rotation).ShouldBe((expectedWidth, expectedHeight));
	}

	/// <summary>
	/// 幅と高さが不明な動画では 0 になることを検証します（#382）。
	/// </summary>
	[Fact]
	public void GetDisplaySize_WithoutSize_ReturnsZero() {
		VideoMetadataFormatter.GetDisplaySize(null, null, 90).ShouldBe((0, 0));
	}

	/// <summary>
	/// 縦横比の判定が整数除算で丸められないことを検証します。
	/// </summary>
	[Fact]
	public void IsWidthConstrained_ShouldCompareAspectRatiosWithoutTruncation() {
		// 1920x1080 を 1000x1000 に収める場合は横長なので幅基準（整数除算だと 1 > 1 で false になっていた）
		VideoMetadataFormatter.IsWidthConstrained(1920, 1080, 1000, 1000).ShouldBeTrue();
		// 1080x1920 の縦長は高さ基準
		VideoMetadataFormatter.IsWidthConstrained(1080, 1920, 1000, 1000).ShouldBeFalse();
		// 元のサイズが 1 未満の比率（サムネイルより小さい動画）でも判定できる
		VideoMetadataFormatter.IsWidthConstrained(320, 180, 1000, 1000).ShouldBeTrue();
	}
}