using System.Globalization;
using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="DecimalSeparatorNormalizer"/> の単体テスト。
/// </summary>
public sealed class DecimalSeparatorNormalizerTests {
	/// <summary>
	/// 小数点・桁区切りの判定規則どおりにインバリアント形式へそろえることを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="preferredDecimalSeparator">区別できない場合に小数点とみなす記号</param>
	/// <param name="expected">期待する文字列</param>
	[Theory]
	// 記号が 1 つで後ろが 3 桁以外なら、地域に関係なく小数点
	[InlineData("1,5GB", ',', "1.5GB")]
	[InlineData("1,5GB", '.', "1.5GB")]
	[InlineData("1.5GB", ',', "1.5GB")]
	[InlineData("f/2,8", '.', "f/2.8")]
	[InlineData("29,97 fps", '.', "29.97 fps")]
	// 記号が 1 つで後ろがちょうど 3 桁なら、指定した小数点記号で判定
	[InlineData("1,024KB", '.', "1024KB")]
	[InlineData("1,024KB", ',', "1.024KB")]
	[InlineData("1.024KB", ',', "1024KB")]
	[InlineData("1.024KB", '.', "1.024KB")]
	// 両方を含む場合は後ろにある方が小数点
	[InlineData("1.234,5", '.', "1234.5")]
	[InlineData("1,234.5", ',', "1234.5")]
	// 同じ記号が複数あり、3 桁ずつなら桁区切り
	[InlineData("1,234,567", '.', "1234567")]
	[InlineData("1.234.567", ',', "1234567")]
	// 規則に当てはまらない数値は変更しない
	[InlineData("1,2,3", '.', "1,2,3")]
	[InlineData("12,34,5", ',', "12,34,5")]
	[InlineData("1.5,2.5", '.', "1.5,2.5")]
	// 区切り記号を含まない文字列や、数字の間にない記号は変更しない
	[InlineData("1/250 sec", '.', "1/250 sec")]
	[InlineData("2048", ',', "2048")]
	[InlineData("a, b.", ',', "a, b.")]
	public void Normalize_FollowsSeparatorRules(string text, char preferredDecimalSeparator, string expected) {
		DecimalSeparatorNormalizer.Normalize(text, preferredDecimalSeparator).ShouldBe(expected);
	}

	/// <summary>
	/// 書式プロバイダーの小数点記号を、区別できない場合の判定に使うことを検証します。
	/// </summary>
	[Fact]
	public void Normalize_UsesProviderDecimalSeparator() {
		var commaDecimal = new NumberFormatInfo { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };
		DecimalSeparatorNormalizer.Normalize("1,500", commaDecimal).ShouldBe("1.500");
		DecimalSeparatorNormalizer.Normalize("1,500", NumberFormatInfo.InvariantInfo).ShouldBe("1500");
	}
}