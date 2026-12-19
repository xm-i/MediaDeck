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