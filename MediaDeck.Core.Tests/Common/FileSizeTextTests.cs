using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.SearchConditions;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="FileSizeText"/> の単体テスト。
/// </summary>
public sealed class FileSizeTextTests {
	/// <summary>
	/// 単位付き・単位なしの表記が 1024 倍ごとのバイト数に変換されることを検証します。
	/// </summary>
	[Theory]
	[InlineData("2048", 2048L)]
	[InlineData("100B", 100L)]
	[InlineData("512k", 512L * 1024)]
	[InlineData("400MB", 400L * 1024 * 1024)]
	[InlineData("400 mb", 400L * 1024 * 1024)]
	[InlineData(" 1.5GB ", 1536L * 1024 * 1024)]
	[InlineData("2TiB", 2L * 1024 * 1024 * 1024 * 1024)]
	[InlineData("1,024KB", 1024L * 1024)]
	public void TryParse_ValidText_ReturnsBytes(string text, long expected) {
		using var _ = new TestCultureScope("ja-JP");
		FileSizeText.TryParse(text, out var bytes).ShouldBeTrue();
		bytes.ShouldBe(expected);
	}

	/// <summary>
	/// カンマを小数点に使う地域では、カンマの小数点とピリオドの桁区切りを読み取れることを検証します。
	/// 「1,5 GB」が桁区切りとして 15 GB にならないことを確認するためのもの。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expected">期待するバイト数</param>
	[Theory]
	[InlineData("1,5GB", 1536L * 1024 * 1024)]
	[InlineData("1,5 GB", 1536L * 1024 * 1024)]
	[InlineData("1.5GB", 1536L * 1024 * 1024)]
	[InlineData("1.024KB", 1024L * 1024)]
	[InlineData("1.234,5MB", 1294467072L)]
	[InlineData("400MB", 400L * 1024 * 1024)]
	public void TryParse_CommaDecimalCulture_ReadsCommaAsDecimal(string text, long expected) {
		var commaDecimal = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
		FileSizeText.TryParse(text, commaDecimal, out var bytes).ShouldBeTrue();
		bytes.ShouldBe(expected);
	}

	/// <summary>
	/// ピリオドを小数点に使う地域では、従来どおりカンマを桁区切りとして読み、小数のカンマも小数点として読むことを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expected">期待するバイト数</param>
	[Theory]
	[InlineData("1,024KB", 1024L * 1024)]
	[InlineData("1,234,567B", 1234567L)]
	[InlineData("1.5GB", 1536L * 1024 * 1024)]
	[InlineData("1,5GB", 1536L * 1024 * 1024)]
	public void TryParse_DotDecimalCulture_KeepsCommaAsGroupSeparator(string text, long expected) {
		FileSizeText.TryParse(text, NumberFormatInfo.InvariantInfo, out var bytes).ShouldBeTrue();
		bytes.ShouldBe(expected);
	}

	/// <summary>
	/// フランス語・ロシア語の単位の表記もバイト数に変換できることを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expected">期待するバイト数</param>
	[Theory]
	[InlineData("1,5 Mo", 1536L * 1024)]
	[InlineData("2 Go", 2L * 1024 * 1024 * 1024)]
	[InlineData("512 Ko", 512L * 1024)]
	[InlineData("100 o", 100L)]
	[InlineData("2 ГБ", 2L * 1024 * 1024 * 1024)]
	[InlineData("1,5 МБ", 1536L * 1024)]
	[InlineData("300 кб", 300L * 1024)]
	[InlineData("100 Б", 100L)]
	public void TryParse_LocalizedUnit_ReturnsBytes(string text, long expected) {
		var commaDecimal = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "\u00a0" };
		FileSizeText.TryParse(text, commaDecimal, out var bytes).ShouldBeTrue();
		bytes.ShouldBe(expected);
	}

	/// <summary>
	/// 表示の単位が UI の言語に、小数点が書式のカルチャに合わせられることを検証します。
	/// </summary>
	/// <param name="bytes">バイト数</param>
	/// <param name="uiCulture">UI のカルチャ</param>
	/// <param name="formatCulture">書式のカルチャ</param>
	/// <param name="expected">期待する文字列</param>
	[Theory]
	[InlineData(0L, "en-US", "en-US", "0 B")]
	[InlineData(1023L, "en-US", "en-US", "1023 B")]
	[InlineData(1536L, "en-US", "en-US", "1.50 KB")]
	[InlineData(1572864L, "ja-JP", "ja-JP", "1.50 MB")]
	[InlineData(1572864L, "fr-FR", "fr-FR", "1,50 Mo")]
	[InlineData(100L, "fr-FR", "fr-FR", "100 o")]
	[InlineData(1610612736L, "ru-RU", "ru-RU", "1,50 ГБ")]
	[InlineData(1572864L, "de-DE", "de-DE", "1,50 MB")]
	[InlineData(1572864L, "fr-FR", "en-US", "1.50 Mo")]
	public void Format_UsesUnitOfUiLanguageAndNumberFormatOfCulture(long bytes, string uiCulture, string formatCulture, string expected) {
		FileSizeText.Format(bytes, new CultureInfo(uiCulture), new CultureInfo(formatCulture)).ShouldBe(expected);
	}

	/// <summary>
	/// 引数なしの表示は現在の UI のカルチャと書式のカルチャを使うことを検証します。
	/// </summary>
	[Fact]
	public void Format_UsesCurrentCultures() {
		using var _ = new TestCultureScope("fr-FR");
		FileSizeText.Format(2048).ShouldBe("2,00 Ko");
		StringUtility.LongToFileSize(2048).ShouldBe("2,00 Ko");
	}

	/// <summary>
	/// 解釈できない表記は失敗することを検証します。
	/// </summary>
	[Theory]
	[InlineData("")]
	[InlineData("  ")]
	[InlineData("MB")]
	[InlineData("abc")]
	[InlineData("-5MB")]
	[InlineData("400XB")]
	public void TryParse_InvalidText_ReturnsFalse(string text) {
		FileSizeText.TryParse(text, out _).ShouldBeFalse();
		FileSizeText.TryParseDisplayedRange(text, out _, out _).ShouldBeFalse();
	}

	/// <summary>
	/// 同じ値に表示されるバイト数の範囲が、付いている単位に応じた幅になることを検証します。
	/// </summary>
	[Theory]
	[InlineData("2048", 2048, 2048)]
	[InlineData("0 MB", 0, 5242)]
	[InlineData("2 KB", 2043, 2053)]
	[InlineData("1.5 MB", 1572864 - 5242, 1572864 + 5242)]
	[InlineData("8388607.999999999 TB", 9223372036854774784 - 5497558138, long.MaxValue)]
	public void TryParseDisplayedRange_ReturnsRoundingWidth(string text, long expectedMin, long expectedMax) {
		FileSizeText.TryParseDisplayedRange(text, out var min, out var max).ShouldBeTrue();
		min.ShouldBe(expectedMin);
		max.ShouldBe(expectedMax);
	}

	/// <summary>
	/// ファイルサイズのプロパティ検索で、単位付きの値から条件式を組み立てられることを検証します。
	/// </summary>
	[Fact]
	public void FileSizeDescriptor_AcceptsUnitText() {
		var descriptor = MediaItemPropertyCatalog.Find("FileSize");
		descriptor.ShouldNotBeNull();
		descriptor.InputKind.ShouldBe(MediaItemPropertyInputKind.FileSize);
		descriptor.Build(SearchTypeComparison.GreaterThanOrEqual, "400MB").ShouldNotBeNull();
		descriptor.Build(SearchTypeComparison.GreaterThanOrEqual, "abc").ShouldBeNull();
	}
}