using MediaDeck.Core.Models.Maps;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="MapViewport"/> の単体テスト。
/// </summary>
public class MapViewportTests {
	/// <summary>
	/// 経度の表示範囲の判定と、表示範囲に合わせた経度を検証します。
	/// </summary>
	/// <param name="longitude">判定する経度</param>
	/// <param name="west">西端</param>
	/// <param name="east">東端</param>
	/// <param name="expectedVisible">表示範囲に含まれるか</param>
	/// <param name="expectedLongitude">表示範囲に合わせた経度（含まれる場合）</param>
	[Theory]
	// 通常の範囲
	[InlineData(135, 130, 140, true, 135)]
	[InlineData(145, 130, 140, false, 0)]
	// 東端が 180 を超えている（スクロールで日付変更線をまたいだ）
	[InlineData(-175, 170, 200, true, 185)]
	[InlineData(175, 170, 200, true, 175)]
	[InlineData(-150, 170, 200, false, 0)]
	// 東端が -180〜180 に正規化されている
	[InlineData(-175, 170, -170, true, 185)]
	[InlineData(0, 170, -170, false, 0)]
	// 西端が -180 を下回っている
	[InlineData(175, -200, -160, true, -185)]
	// 360 度以上を表示している
	[InlineData(10, -300, 300, true, 10)]
	public void TryGetVisibleLongitude_ReturnsExpected(double longitude, double west, double east, bool expectedVisible, double expectedLongitude) {
		var visible = MapViewport.TryGetVisibleLongitude(longitude, west, east, out var visibleLongitude);

		visible.ShouldBe(expectedVisible);
		if (expectedVisible) {
			visibleLongitude.ShouldBe(expectedLongitude, 1e-9);
		}
	}
}