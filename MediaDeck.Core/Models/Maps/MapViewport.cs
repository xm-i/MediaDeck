namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// 地図の表示範囲に関する計算を行うクラス。
/// </summary>
public static class MapViewport {
	/// <summary>
	/// 経度が表示範囲（西端から東端）に含まれるかを判定し、含まれる場合は表示範囲に合わせた経度を返します。
	/// </summary>
	/// <remarks>
	/// 地図をスクロールすると表示範囲の経度は ±180 を超えたり（例: 170〜200）、日付変更線をまたいで西端が東端より大きくなったり
	/// （例: 170〜-170）するため、経度を 360 度単位でずらして判定する。返す経度は表示範囲内の値（例: -175 → 185）で、
	/// 画面座標への変換に使うとピンが表示中の地図の上に置かれる。
	/// </remarks>
	/// <param name="longitude">判定する経度</param>
	/// <param name="west">表示範囲の西端の経度</param>
	/// <param name="east">表示範囲の東端の経度</param>
	/// <param name="visibleLongitude">表示範囲に合わせた経度</param>
	/// <returns>表示範囲に含まれる場合は <c>true</c></returns>
	public static bool TryGetVisibleLongitude(double longitude, double west, double east, out double visibleLongitude) {
		var width = east - west;
		if (width < 0) {
			// 日付変更線をまたいで、東端が -180〜180 に正規化されている
			width += 360;
		}

		var offset = (longitude - west) % 360;
		if (offset < 0) {
			offset += 360;
		}
		visibleLongitude = west + offset;
		if (width >= 360) {
			return true;
		}
		return offset <= width;
	}
}