using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="DurationText"/> の単体テスト。
/// </summary>
public sealed class DurationTextTests {
	/// <summary>
	/// 秒数・コロン表記・単位付き表記の有効な入力が正しく秒数に変換されることを検証します。
	/// </summary>
	[Theory]
	[InlineData("0", 0d)]
	[InlineData("600", 600d)]
	[InlineData("90.5", 90.5d)]
	[InlineData(" 600 ", 600d)]
	[InlineData("0:45", 45d)]
	[InlineData("10:00", 600d)]
	[InlineData("1:30:00", 5400d)]
	[InlineData("1:02:03.5", 3723.5d)]
	[InlineData("25:00:00", 90000d)]
	[InlineData("600s", 600d)]
	[InlineData("30sec", 30d)]
	[InlineData("10m", 600d)]
	[InlineData("10min", 600d)]
	[InlineData("1.5h", 5400d)]
	[InlineData("2hours", 7200d)]
	[InlineData("1h30m", 5400d)]
	[InlineData("1h 30m 15s", 5415d)]
	[InlineData("1HR 2MIN 3.5SEC", 3723.5d)]
	public void TryParse_ValidInput_ReturnsExpectedSeconds(string text, double expectedSeconds) {
		DurationText.TryParse(text, out var seconds).ShouldBeTrue();
		seconds.ShouldBe(expectedSeconds, 1e-6);
	}

	/// <summary>
	/// 対応言語の単位で書いた入力が秒数に変換されることを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expectedSeconds">期待する秒数</param>
	[Theory]
	[InlineData("1分30秒", 90d)]
	[InlineData("1時間30分", 5400d)]
	[InlineData("2小时", 7200d)]
	[InlineData("5分钟", 300d)]
	[InlineData("3分鐘 20秒", 200d)]
	[InlineData("1시간 30분", 5400d)]
	[InlineData("45초", 45d)]
	[InlineData("1 Std. 30 Min.", 5400d)]
	[InlineData("2 Stunden", 7200d)]
	[InlineData("10 Sek.", 10d)]
	[InlineData("1 hora 5 minutos", 3900d)]
	[InlineData("2 heures 30 minutes", 9000d)]
	[InlineData("1 ora 10 minuti", 4200d)]
	[InlineData("2 ч 5 мин", 7500d)]
	[InlineData("10 сек", 10d)]
	public void TryParse_LocalizedUnit_ReturnsExpectedSeconds(string text, double expectedSeconds) {
		DurationText.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var seconds).ShouldBeTrue();
		seconds.ShouldBe(expectedSeconds, 1e-6);
	}

	/// <summary>
	/// カンマを小数点に使う地域では、カンマの小数点を読み取れることを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expectedSeconds">期待する秒数</param>
	[Theory]
	[InlineData("1,5 min", 90d)]
	[InlineData("1,5", 1.5d)]
	[InlineData("1,200", 1.2d)]
	[InlineData("1:02:03,5", 3723.5d)]
	[InlineData("1,5 мин", 90d)]
	[InlineData("90.5", 90.5d)]
	public void TryParse_CommaDecimalCulture_ReadsCommaAsDecimal(string text, double expectedSeconds) {
		DurationText.TryParse(text, new System.Globalization.CultureInfo("de-DE"), out var seconds).ShouldBeTrue();
		seconds.ShouldBe(expectedSeconds, 1e-6);
	}

	/// <summary>
	/// ピリオドを小数点に使う地域でも、桁区切りとみなせないカンマは小数点として読み、3 桁が続くカンマは桁区切りとして読むことを検証します。
	/// </summary>
	/// <param name="text">入力文字列</param>
	/// <param name="expectedSeconds">期待する秒数</param>
	[Theory]
	[InlineData("1,5", 1.5d)]
	[InlineData("1,5 min", 90d)]
	[InlineData("1,200", 1200d)]
	public void TryParse_DotDecimalCulture_ReadsAmbiguousCommaByCulture(string text, double expectedSeconds) {
		DurationText.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var seconds).ShouldBeTrue();
		seconds.ShouldBe(expectedSeconds, 1e-6);
	}

	/// <summary>
	/// 空文字・負数・範囲外・重複単位などの不正入力で <c>false</c> を返すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("-1")]
	[InlineData("-10m")]
	[InlineData("1e3")]
	[InlineData("abc")]
	[InlineData("1:60")]
	[InlineData("1:60:00")]
	[InlineData("1:00:60")]
	[InlineData(":30")]
	[InlineData("10:")]
	[InlineData("1:2:3:4")]
	[InlineData("10m5m")]
	[InlineData("1h 2h")]
	[InlineData("10m30")]
	[InlineData("10d")]
	[InlineData("10MB")]
	[InlineData("1分1分")]
	[InlineData("1分30")]
	[InlineData("1 Tag")]
	public void TryParse_InvalidInput_ReturnsFalse(string? text) {
		DurationText.TryParse(text, out _).ShouldBeFalse();
	}

	/// <summary>
	/// 秒数が <c>m:ss</c> または <c>h:mm:ss</c> 形式へ正しくフォーマットされることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0d, "0:00")]
	[InlineData(45d, "0:45")]
	[InlineData(600d, "10:00")]
	[InlineData(3661d, "1:01:01")]
	[InlineData(90000d, "25:00:00")]
	[InlineData(1.5d, "0:01.5")]
	[InlineData(59.9999d, "1:00")]
	[InlineData(3599.9999d, "1:00:00")]
	[InlineData(-5d, "0:00")]
	[InlineData(double.NaN, "0:00")]
	[InlineData(double.PositiveInfinity, "0:00")]
	public void Format_ReturnsExpectedString(double seconds, string expected) {
		DurationText.Format(seconds).ShouldBe(expected);
	}
}