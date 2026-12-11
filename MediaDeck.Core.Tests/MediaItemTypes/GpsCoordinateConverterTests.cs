using MediaDeck.MediaItemTypes.Image.Utils;
using MetadataExtractor;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="GpsCoordinateConverter"/> の単体テスト。
/// </summary>
public sealed class GpsCoordinateConverterTests {
	private static Rational[] Dms(long d, long m, long s) {
		return [new Rational(d, 1), new Rational(m, 1), new Rational(s, 1)];
	}

	/// <summary>
	/// 北緯・東経の度分秒が 10 進数の度に変換されることを検証します。
	/// </summary>
	[Fact]
	public void Convert_NorthEast_ShouldReturnPositiveDegrees() {
		var result = GpsCoordinateConverter.Convert(Dms(35, 30, 0), "N", Dms(139, 45, 36), "E", null, null);

		result.ShouldNotBeNull();
		result.Value.Latitude.ShouldBe(35.5, 1e-9);
		result.Value.Longitude.ShouldBe(139.76, 1e-9);
		result.Value.Altitude.ShouldBeNull();
	}

	/// <summary>
	/// 南緯・西経が負の値になり、方位の大文字・小文字と空白を無視することを検証します。
	/// </summary>
	[Fact]
	public void Convert_SouthWestWithLooseRef_ShouldReturnNegativeDegrees() {
		var result = GpsCoordinateConverter.Convert(Dms(33, 0, 0), " s ", Dms(70, 0, 0), "w", null, null);

		result.ShouldNotBeNull();
		result.Value.Latitude.ShouldBe(-33);
		result.Value.Longitude.ShouldBe(-70);
	}

	/// <summary>
	/// 高度の基準が 1（海面下）のとき高度が負の値になることを検証します。
	/// </summary>
	[Fact]
	public void Convert_BelowSeaLevel_ShouldReturnNegativeAltitude() {
		var result = GpsCoordinateConverter.Convert(Dms(31, 30, 0), "N", Dms(35, 30, 0), "E", new Rational(430, 1), 1);

		result.ShouldNotBeNull();
		result.Value.Altitude.ShouldBe(-430);
	}

	/// <summary>
	/// 度・分・秒の要素数が 3 でない壊れた GPS 情報は、例外にならず座標なしになることを検証します。
	/// </summary>
	[Fact]
	public void Convert_WhenDmsLengthIsInvalid_ShouldReturnNull() {
		Rational[] broken = [new Rational(35, 1), new Rational(30, 1)];

		GpsCoordinateConverter.Convert(broken, "N", Dms(139, 0, 0), "E", null, null).ShouldBeNull();
		GpsCoordinateConverter.Convert(Dms(35, 0, 0), "N", [], "E", null, null).ShouldBeNull();
	}

	/// <summary>
	/// 方位がない、または範囲外の座標は座標なしになることを検証します。
	/// </summary>
	[Fact]
	public void Convert_WhenRefMissingOrOutOfRange_ShouldReturnNull() {
		GpsCoordinateConverter.Convert(Dms(35, 0, 0), null, Dms(139, 0, 0), "E", null, null).ShouldBeNull();
		GpsCoordinateConverter.Convert(Dms(95, 0, 0), "N", Dms(139, 0, 0), "E", null, null).ShouldBeNull();
		GpsCoordinateConverter.Convert(Dms(35, 0, 0), "N", Dms(181, 0, 0), "E", null, null).ShouldBeNull();
	}
}