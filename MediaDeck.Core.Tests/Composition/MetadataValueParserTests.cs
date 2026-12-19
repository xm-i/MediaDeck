using MediaDeck.Composition.Tables.Metadata;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="MetadataValueParser"/> のユニットテストクラスです。
/// </summary>
public class MetadataValueParserTests {
	/// <summary>
	/// F値（f/2.8 など）を数値へ正しく変換し、不正文字列を <c>null</c> にすることを確認します。
	/// </summary>
	[Theory]
	[InlineData("f/2.8", 2.8)]
	[InlineData("F/1.4", 1.4)]
	[InlineData("2.8", 2.8)]
	[InlineData("f 4", 4.0)]
	[InlineData("F5.6", 5.6)]
	[InlineData("f/2,8", 2.8)]
	[InlineData("F/1,4", 1.4)]
	[InlineData("Auto", null)]
	[InlineData("f/-2.0", null)]
	[InlineData("", null)]
	public void TryParseNumber_FNumber_ParsesExpected(string input, double? expected) {
		var actual = MetadataValueParser.TryParseNumber(input, MetadataValueKind.FNumber);
		if (expected is null) {
			actual.ShouldBeNull();
		} else {
			actual.ShouldNotBeNull();
			actual.Value.ShouldBe(expected.Value, 1e-6);
		}
	}

	/// <summary>
	/// シャッター速度（1/250 sec、0.5 sec など）を秒単位の数値へ変換することを確認します。
	/// </summary>
	[Theory]
	[InlineData("1/250 sec", 0.004)]
	[InlineData("1/250 s", 0.004)]
	[InlineData("1/250", 0.004)]
	[InlineData("0.5 sec", 0.5)]
	[InlineData("0,5 sec", 0.5)]
	[InlineData("1/1,6 sec", 0.625)]
	[InlineData("2", 2.0)]
	[InlineData("1/0 sec", null)]
	[InlineData("Auto", null)]
	[InlineData("2024:05:01", null)]
	public void TryParseNumber_ExposureTime_ParsesExpected(string input, double? expected) {
		var actual = MetadataValueParser.TryParseNumber(input, MetadataValueKind.ExposureTime);
		if (expected is null) {
			actual.ShouldBeNull();
		} else {
			actual.ShouldNotBeNull();
			actual.Value.ShouldBe(expected.Value, 1e-6);
		}
	}

	/// <summary>
	/// 整数・単位付き小数（mm / fps / kbps / EV / pixels など）を正しく解析することを確認します。
	/// </summary>
	[Theory]
	[InlineData("400", MetadataValueKind.Integer, 400.0)]
	[InlineData("1200 pixels", MetadataValueKind.Integer, 1200.0)]
	[InlineData("1.5", MetadataValueKind.Integer, null)]
	[InlineData("50 mm", MetadataValueKind.Decimal, 50.0)]
	[InlineData("29.97 fps", MetadataValueKind.Decimal, 29.97)]
	[InlineData("29,97 fps", MetadataValueKind.Decimal, 29.97)]
	[InlineData("28,5 mm", MetadataValueKind.Decimal, 28.5)]
	[InlineData("1,600", MetadataValueKind.Integer, 1600.0)]
	[InlineData("1,5", MetadataValueKind.Integer, null)]
	[InlineData("4500 kbps", MetadataValueKind.Decimal, 4500.0)]
	[InlineData("+1/3 EV", MetadataValueKind.Decimal, 1.0 / 3.0)]
	[InlineData("-2/3 EV", MetadataValueKind.Decimal, -2.0 / 3.0)]
	[InlineData("1920x1080", MetadataValueKind.Decimal, null)]
	[InlineData("2024:05:01 12:34:56", MetadataValueKind.Decimal, null)]
	public void TryParseNumber_NumericKinds_ParseExpected(string input, MetadataValueKind kind, double? expected) {
		var actual = MetadataValueParser.TryParseNumber(input, kind);
		if (expected is null) {
			actual.ShouldBeNull();
		} else {
			actual.ShouldNotBeNull();
			actual.Value.ShouldBe(expected.Value, 1e-6);
		}
	}

	/// <summary>
	/// EXIF 日時・日付のみ・動画コンテナ作成日時を正しく解析することを確認します。
	/// </summary>
	[Fact]
	public void TryParseDate_ParsesExifDateOnlyAndVideoCreationTime() {
		MetadataValueParser.TryParseDate("2024:05:01 12:34:56").ShouldBe(new DateTime(2024, 5, 1, 12, 34, 56));
		MetadataValueParser.TryParseDate("2024:05:01").ShouldBe(new DateTime(2024, 5, 1));
		MetadataValueParser.TryParseDate("2024-05-01").ShouldBe(new DateTime(2024, 5, 1));
		MetadataValueParser.TryParseDate("2024-05-01T03:34:56Z").ShouldNotBeNull();
		MetadataValueParser.TryParseDate("0000:00:00 00:00:00").ShouldBeNull();
		MetadataValueParser.TryParseDate("not a date").ShouldBeNull();
	}
}