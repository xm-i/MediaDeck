using MediaDeck.Core.Services.Geocoding;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Geocoding;

/// <summary>
/// <see cref="Mdpg1Polygon"/> の単体テスト。
/// </summary>
public sealed class Mdpg1PolygonTests {
	/// <summary>
	/// 外輪・穴あき・水平辺・頂点高さ一致で正しく点包含判定できることを検証します。
	/// </summary>
	[Theory]
	[InlineData(10_000)]
	[InlineData(100_000)]
	public void ContainsPoint_WithHoleAndBoundaries_ReturnsExpected(int scale) {
		var blob = EncodeMdpg1(
			scale,
			[(139.0, 35.0), (140.0, 35.0), (140.0, 36.0), (139.0, 36.0)],
			[(139.4, 35.4), (139.6, 35.4), (139.6, 35.6), (139.4, 35.6)]);

		Mdpg1Polygon.ContainsPoint(blob, 139.2, 35.2, scale).ShouldBeTrue();
		Mdpg1Polygon.ContainsPoint(blob, 139.2, 35.4, scale).ShouldBeTrue();
		Mdpg1Polygon.ContainsPoint(blob, 139.5, 35.5, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(blob, 138.9, 35.5, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(blob, 139.5, 36.1, scale).ShouldBeFalse();

		// 水平辺上でも例外にならないこと
		_ = Mdpg1Polygon.ContainsPoint(blob, 139.5, 35.0, scale);
		_ = Mdpg1Polygon.ContainsPoint(blob, 139.5, 36.0, scale);
	}

	/// <summary>
	/// 南半球・西半球の負座標を含むポリゴンでも正しく包含判定できることを検証します。
	/// </summary>
	[Fact]
	public void ContainsPoint_NegativeHemisphereCoordinates_ReturnsExpected() {
		const int scale = 100_000;
		var blob = EncodeMdpg1(
			scale,
			[(-74.05, -33.90), (-73.95, -33.90), (-73.95, -33.80), (-74.05, -33.80)],
			[(-74.02, -33.87), (-73.98, -33.87), (-73.98, -33.83), (-74.02, -33.83)]);

		Mdpg1Polygon.ContainsPoint(blob, -74.03, -33.85, scale).ShouldBeTrue();
		Mdpg1Polygon.ContainsPoint(blob, -74.00, -33.85, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(blob, -73.90, -33.85, scale).ShouldBeFalse();
	}

	/// <summary>
	/// 退化した穴リング（3 頂点未満）はスキップされ、退化した外輪は <see langword="false"/> になることを検証します。
	/// </summary>
	[Fact]
	public void ContainsPoint_DegenerateRings_HandledSafely() {
		const int scale = 100_000;
		var validOuterWithTinyHole = EncodeMdpg1(
			scale,
			[(139.0, 35.0), (140.0, 35.0), (140.0, 36.0), (139.0, 36.0)],
			[(139.2, 35.2), (139.3, 35.2)]);
		Mdpg1Polygon.ContainsPoint(validOuterWithTinyHole, 139.5, 35.5, scale).ShouldBeTrue();

		var degenerateOuter = EncodeMdpg1(scale, [(139.0, 35.0), (139.5, 35.5)]);
		Mdpg1Polygon.ContainsPoint(degenerateOuter, 139.2, 35.2, scale).ShouldBeFalse();
	}

	/// <summary>
	/// 空・切り詰め・不正な入力に対して例外を投げず <see langword="false"/> を返すことを検証します。
	/// </summary>
	[Fact]
	public void ContainsPoint_InvalidOrTruncatedInputs_ReturnsFalse() {
		const int scale = 100_000;
		var valid = EncodeMdpg1(scale, [(139.0, 35.0), (140.0, 35.0), (140.0, 36.0)]);

		Mdpg1Polygon.ContainsPoint([], 139.2, 35.2, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint([0x00], 139.2, 35.2, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(valid.AsSpan(0, valid.Length - 1), 139.2, 35.2, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(valid, 139.2, 35.2, 0).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(valid, double.NaN, 35.2, scale).ShouldBeFalse();
		Mdpg1Polygon.ContainsPoint(valid, 139.2, double.PositiveInfinity, scale).ShouldBeFalse();
	}

	/// <summary>
	/// テスト用にリング一覧を <c>MDPG1</c> 形式バイト列へエンコードします。
	/// </summary>
	internal static byte[] EncodeMdpg1(int scale, params (double Lon, double Lat)[][] rings) {
		var buffer = new List<byte>();
		WriteUVarint(buffer, (ulong)rings.Length);
		foreach (var ring in rings) {
			WriteUVarint(buffer, (ulong)ring.Length);
			long prevLon = 0;
			long prevLat = 0;
			foreach (var (lon, lat) in ring) {
				var qLon = (long)Math.Round(lon * scale);
				var qLat = (long)Math.Round(lat * scale);
				WriteUVarint(buffer, ZigZagEncode(qLon - prevLon));
				WriteUVarint(buffer, ZigZagEncode(qLat - prevLat));
				prevLon = qLon;
				prevLat = qLat;
			}
		}
		return [.. buffer];
	}

	private static void WriteUVarint(List<byte> buffer, ulong value) {
		while (value >= 0x80) {
			buffer.Add((byte)((value & 0x7F) | 0x80));
			value >>= 7;
		}
		buffer.Add((byte)value);
	}

	private static ulong ZigZagEncode(long value) {
		return value >= 0 ? (ulong)value << 1 : ((ulong)-value << 1) - 1;
	}
}