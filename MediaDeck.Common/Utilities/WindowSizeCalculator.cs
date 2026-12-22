namespace MediaDeck.Common.Utilities;

/// <summary>
/// ディスプレイの拡大率を考慮して、ウィンドウの大きさと位置（物理ピクセル）を計算するユーティリティ。
/// </summary>
public static class WindowSizeCalculator {
	/// <summary>
	/// 拡大率として使える値かどうかを判定します。
	/// </summary>
	/// <param name="scale">拡大率（100% は 1.0）</param>
	/// <returns>正の有限値の場合は <see langword="true"/></returns>
	public static bool IsValidScale(double scale) {
		return double.IsFinite(scale) && scale > 0;
	}

	/// <summary>
	/// 拡大率 100% を基準にした長さを、指定した拡大率での物理ピクセルに変換します。
	/// </summary>
	/// <param name="length">拡大率 100% を基準にした長さ</param>
	/// <param name="scale">表示先の拡大率。使えない値の場合は 100% とみなす</param>
	/// <returns>物理ピクセルでの長さ</returns>
	public static int ToPhysical(int length, double scale) {
		return ConvertScale(length, 1.0, scale);
	}

	/// <summary>
	/// ある拡大率での物理ピクセルの長さを、別の拡大率でも同じ大きさに見える長さに変換します。
	/// </summary>
	/// <param name="length">変換元の拡大率での長さ（物理ピクセル）</param>
	/// <param name="fromScale">変換元の拡大率。使えない値の場合は 100% とみなす</param>
	/// <param name="toScale">変換先の拡大率。使えない値の場合は 100% とみなす</param>
	/// <returns>変換先の拡大率での長さ（物理ピクセル）</returns>
	public static int ConvertScale(int length, double fromScale, double toScale) {
		var from = IsValidScale(fromScale) ? fromScale : 1.0;
		var to = IsValidScale(toScale) ? toScale : 1.0;
		return (int)Math.Round(length * (to / from), MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// ウィンドウが作業領域の外にはみ出さない開始位置を計算します（横方向と縦方向で別々に呼び出します）。
	/// 作業領域より大きい場合は、タイトルバーを操作できるよう作業領域の始点にそろえます。
	/// </summary>
	/// <param name="position">希望する開始位置</param>
	/// <param name="length">ウィンドウの長さ</param>
	/// <param name="areaStart">作業領域の始点</param>
	/// <param name="areaLength">作業領域の長さ</param>
	/// <returns>はみ出さない開始位置</returns>
	public static int ClampPosition(int position, int length, int areaStart, int areaLength) {
		return Math.Max(areaStart, Math.Min(position, areaStart + areaLength - length));
	}
}