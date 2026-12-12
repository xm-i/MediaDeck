using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="RateDisplayUtility"/> の単体テスト。
/// </summary>
public sealed class RateDisplayUtilityTests {
	/// <summary>
	/// 未評価（負の値）は「—」、評価済みは数値の文字列に変換されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(-1, "—")]
	[InlineData(-5, "—")]
	[InlineData(0, "0")]
	[InlineData(1, "1")]
	[InlineData(5, "5")]
	public void ToDisplayText_ReturnsDashForUnratedAndNumberOtherwise(int rate, string expected) {
		RateDisplayUtility.ToDisplayText(rate).ShouldBe(expected);
	}

	/// <summary>
	/// キャプションは未評価（負の値・NaN）で空文字列、評価済みは小数第1位までの文字列になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(-1d, "")]
	[InlineData(double.NaN, "")]
	[InlineData(0d, "0")]
	[InlineData(3d, "3")]
	[InlineData(2.5d, "2.5")]
	[InlineData(3.333d, "3.3")]
	public void ToCaptionText_ReturnsEmptyForUnratedAndFormattedValueOtherwise(double rate, string expected) {
		RateDisplayUtility.ToCaptionText(rate).ShouldBe(expected);
	}
}