using System.Globalization;

namespace MediaDeck.Composition.Interfaces.Primitives;

/// <summary>
/// <see cref="IGpsLocation"/> の拡張メソッド。
/// </summary>
public static class GpsLocationExtensions {
	/// <summary>
	/// 緯度・経度を表示用の文字列にします（例: <c>35.681236, 139.767125</c>）。
	/// </summary>
	/// <remarks>
	/// 座標は地図サービスなどへそのまま貼り付けられるよう、表示言語にかかわらず小数点を <c>.</c>、区切りを <c>, </c> にする
	/// （カンマを小数点に使う言語で <c>35,68 139,76</c> のように区切りと紛れないようにするため）。
	/// </remarks>
	/// <param name="location">位置。</param>
	/// <returns>表示用の文字列。</returns>
	public static string ToCoordinateText(this IGpsLocation location) {
		ArgumentNullException.ThrowIfNull(location);
		return string.Create(CultureInfo.InvariantCulture, $"{location.Latitude:0.######}, {location.Longitude:0.######}");
	}
}