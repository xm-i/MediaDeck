using MetadataExtractor;

namespace MediaDeck.MediaItemTypes.Image.Utils;

/// <summary>
/// GPS 座標（10 進数の度）
/// </summary>
/// <param name="Latitude">緯度（南緯は負）</param>
/// <param name="Longitude">経度（西経は負）</param>
/// <param name="Altitude">高度（海面下は負）。取得できない場合は null</param>
public readonly record struct GpsCoordinate(double Latitude, double Longitude, double? Altitude);

/// <summary>
/// EXIF の GPS 情報（度・分・秒の分数配列と方位）を 10 進数の座標に変換するクラス。
/// </summary>
/// <remarks>
/// 要素数の不足、分母 0 による非数、範囲外の値など、壊れた GPS 情報は例外にせず「座標なし」として扱う。
/// </remarks>
public static class GpsCoordinateConverter {
	/// <summary>
	/// GPS 情報を座標に変換します。
	/// </summary>
	/// <param name="latitude">緯度（度・分・秒）</param>
	/// <param name="latitudeRef">緯度の方位（N / S）</param>
	/// <param name="longitude">経度（度・分・秒）</param>
	/// <param name="longitudeRef">経度の方位（E / W）</param>
	/// <param name="altitude">高度</param>
	/// <param name="altitudeRef">高度の基準（1 なら海面下）</param>
	/// <returns>変換した座標。緯度・経度が不正な場合は null</returns>
	public static GpsCoordinate? Convert(Rational[]? latitude, string? latitudeRef, Rational[]? longitude, string? longitudeRef, Rational? altitude, byte? altitudeRef) {
		if (latitudeRef is null || longitudeRef is null) {
			return null;
		}
		if (!TryToDegrees(latitude, out var lat) || !TryToDegrees(longitude, out var lon)) {
			return null;
		}

		lat *= IsRef(latitudeRef, "S") ? -1 : 1;
		lon *= IsRef(longitudeRef, "W") ? -1 : 1;
		if (lat is < -90 or > 90 || lon is < -180 or > 180) {
			return null;
		}

		double? alt = null;
		if (altitude is { } altitudeValue) {
			var value = altitudeValue.ToDouble();
			if (double.IsFinite(value)) {
				alt = value * (altitudeRef == 1 ? -1 : 1);
			}
		}

		return new GpsCoordinate(lat, lon, alt);
	}

	/// <summary>
	/// 度・分・秒の分数配列を 10 進数の度に変換します。
	/// </summary>
	/// <param name="dms">度・分・秒</param>
	/// <param name="degrees">変換結果</param>
	/// <returns>変換できた場合は true</returns>
	private static bool TryToDegrees(Rational[]? dms, out double degrees) {
		degrees = 0;
		if (dms is not { Length: 3 }) {
			return false;
		}

		var d = dms[0].ToDouble();
		var m = dms[1].ToDouble();
		var s = dms[2].ToDouble();
		if (!double.IsFinite(d) || !double.IsFinite(m) || !double.IsFinite(s)) {
			return false;
		}

		degrees = d + (m / 60) + (s / 3600);
		return true;
	}

	/// <summary>
	/// 方位文字列が指定の方位かどうかを、前後の空白と大文字・小文字を無視して判定します。
	/// </summary>
	/// <param name="value">方位文字列</param>
	/// <param name="expected">期待する方位</param>
	/// <returns>一致する場合は true</returns>
	private static bool IsRef(string value, string expected) {
		return string.Equals(value.Trim(), expected, StringComparison.OrdinalIgnoreCase);
	}
}