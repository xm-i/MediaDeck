using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="WindowsDateFormat"/> の単体テスト。
/// </summary>
public sealed class WindowsDateFormatTests {
	/// <summary>
	/// 年・月・日の数字と区切りだけの書式が、桁数と区切りを保って変換されることを検証します。
	/// </summary>
	/// <param name="pattern">.NET の短い日付の書式</param>
	/// <param name="expected">期待する書式</param>
	[Theory]
	[InlineData("yyyy/MM/dd", "{year.full}/{month.integer(2)}/{day.integer(2)}")]
	[InlineData("dd.MM.yyyy", "{day.integer(2)}.{month.integer(2)}.{year.full}")]
	[InlineData("M/d/yyyy", "{month.integer}/{day.integer}/{year.full}")]
	[InlineData("dd-MM-yy", "{day.integer(2)}-{month.integer(2)}-{year.abbreviated(2)}")]
	[InlineData("yyyy. M. d.", "{year.full}. {month.integer}. {day.integer}.")]
	public void FromShortDatePattern_NumericDate_KeepsOrderAndSeparators(string pattern, string expected) {
		WindowsDateFormat.FromShortDatePattern(pattern).ShouldBe(expected);
	}

	/// <summary>
	/// 曜日・元号・月の名前・引用符などを含む書式は、地域設定の短い日付にすることを検証します。
	/// </summary>
	/// <param name="pattern">.NET の短い日付の書式</param>
	[Theory]
	[InlineData("")]
	[InlineData("yyyy/MM/dd (ddd)")]
	[InlineData("gg y/M/d")]
	[InlineData("dd-MMM-yyyy")]
	[InlineData("yyyy'年'M'月'd'日'")]
	public void FromShortDatePattern_Unsupported_ReturnsRegionalShortDate(string pattern) {
		WindowsDateFormat.FromShortDatePattern(pattern).ShouldBe(WindowsDateFormat.RegionalShortDate);
	}
}