using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="CoordinateText"/> の単体テスト。
/// </summary>
public sealed class CoordinateTextTests {
	/// <summary>
	/// 緯度の入力を、地域設定にかかわらず小数点 <c>.</c> / <c>,</c> のどちらでも読めることを検証します。
	/// </summary>
	/// <param name="culture">地域設定</param>
	/// <param name="text">入力文字列</param>
	/// <param name="expected">期待する緯度</param>
	[Theory]
	[InlineData("ja-JP", "35.681236", 35.681236)]
	[InlineData("ja-JP", "35,681", 35.681)]
	[InlineData("de-DE", "35,681", 35.681)]
	[InlineData("de-DE", "35.681", 35.681)]
	[InlineData("en-US", "-33.8688", -33.8688)]
	[InlineData("en-US", " 90 ", 90d)]
	[InlineData("en-US", "-90", -90d)]
	[InlineData("en-US", "35.5°", 35.5)]
	[InlineData("en-US", "\u221233.5", -33.5)]
	[InlineData("ja-JP", "３５．５", 35.5)]
	public void TryParseLatitude_ParsesDegrees(string culture, string text, double expected) {
		using var cultureScope = new TestCultureScope(culture);

		CoordinateText.TryParseLatitude(text, out var latitude).ShouldBeTrue();
		latitude.ShouldBe(expected, 1e-9);
	}

	/// <summary>
	/// 空欄・数値でない入力・範囲外の緯度を受け付けないことを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData(null)]
	[InlineData("abc")]
	[InlineData("90.0001")]
	[InlineData("-91")]
	[InlineData("NaN")]
	[InlineData("1e2")]
	public void TryParseLatitude_RejectsInvalidInput(string? text) {
		using var cultureScope = new TestCultureScope("en-US");

		CoordinateText.TryParseLatitude(text, out _).ShouldBeFalse();
	}

	/// <summary>
	/// 経度は -180〜180 を受け付け、範囲外を受け付けないことを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expected">変換できるか</param>
	[Theory]
	[InlineData("139.767125", true)]
	[InlineData("180", true)]
	[InlineData("-180", true)]
	[InlineData("180.5", false)]
	[InlineData("-181", false)]
	public void TryParseLongitude_ChecksRange(string text, bool expected) {
		using var cultureScope = new TestCultureScope("en-US");

		CoordinateText.TryParseLongitude(text, out _).ShouldBe(expected);
	}
}