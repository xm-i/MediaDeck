using System.Runtime.InteropServices;
using MediaDeck.Common.Utilities;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ディスプレイの拡大率を取得し、拡大率に合わせてウィンドウを配置するヘルパークラス。
/// <see cref="AppWindow"/> の位置と大きさは物理ピクセルで指定するため、高 DPI 環境では拡大率を反映しないとウィンドウが小さくなる。
/// </summary>
public static partial class DisplayScaleHelper {
	/// <summary>
	/// 拡大率 100% のときの DPI。
	/// </summary>
	private const double DefaultDpi = 96.0;

	/// <summary>
	/// ウィンドウがあるディスプレイを取得します。
	/// </summary>
	/// <param name="appWindow">対象のウィンドウ</param>
	/// <returns>ウィンドウがあるディスプレイ。画面外にある場合は最も近いディスプレイ</returns>
	public static DisplayArea GetDisplayArea(AppWindow appWindow) {
		return DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
	}

	/// <summary>
	/// ディスプレイの拡大率を取得します。ウィンドウの内容を読み込む前でも取得できます。
	/// </summary>
	/// <param name="displayArea">対象のディスプレイ</param>
	/// <returns>拡大率（100% は 1.0）。取得できない場合は 1.0</returns>
	public static double GetScale(DisplayArea displayArea) {
		var monitor = Win32Interop.GetMonitorFromDisplayId(displayArea.DisplayId);
		return NativeMethods.GetDpiForMonitor(monitor, NativeMethods.MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 && dpiX > 0
			? dpiX / DefaultDpi
			: 1.0;
	}

	/// <summary>
	/// 拡大率 100% を基準にした大きさを、ディスプレイの拡大率に合わせ、作業領域に収まる物理ピクセルの大きさに変換します。
	/// </summary>
	/// <param name="width">幅（拡大率 100% 基準）</param>
	/// <param name="height">高さ（拡大率 100% 基準）</param>
	/// <param name="displayArea">表示先のディスプレイ</param>
	/// <returns>物理ピクセルでの大きさ</returns>
	public static SizeInt32 ToPhysicalSize(int width, int height, DisplayArea displayArea) {
		var scale = GetScale(displayArea);
		return FitToWorkArea(WindowSizeCalculator.ToPhysical(width, scale), WindowSizeCalculator.ToPhysical(height, scale), displayArea);
	}

	/// <summary>
	/// 大きさをディスプレイの作業領域に収まるようにします。
	/// </summary>
	/// <param name="width">幅（物理ピクセル）</param>
	/// <param name="height">高さ（物理ピクセル）</param>
	/// <param name="displayArea">表示先のディスプレイ</param>
	/// <returns>作業領域に収まる大きさ</returns>
	public static SizeInt32 FitToWorkArea(int width, int height, DisplayArea displayArea) {
		var workArea = displayArea.WorkArea;
		return new SizeInt32(Math.Min(width, workArea.Width), Math.Min(height, workArea.Height));
	}

	/// <summary>
	/// 指定した範囲の中央にウィンドウを配置します。ディスプレイの作業領域からはみ出す場合は、収まる位置にずらします。
	/// </summary>
	/// <param name="appWindow">対象のウィンドウ</param>
	/// <param name="size">ウィンドウの大きさ（物理ピクセル）</param>
	/// <param name="area">中央の基準にする範囲（物理ピクセル）</param>
	/// <param name="displayArea">表示先のディスプレイ</param>
	public static void PlaceAtCenter(AppWindow appWindow, SizeInt32 size, RectInt32 area, DisplayArea displayArea) {
		var x = area.X + ((area.Width - size.Width) / 2);
		var y = area.Y + ((area.Height - size.Height) / 2);
		MoveAndResize(appWindow, ClampToWorkArea(new RectInt32(x, y, size.Width, size.Height), displayArea));
	}

	/// <summary>
	/// ウィンドウの範囲を、ディスプレイの作業領域からはみ出さない位置にずらします。
	/// </summary>
	/// <param name="bounds">ウィンドウの範囲（物理ピクセル）</param>
	/// <param name="displayArea">表示先のディスプレイ</param>
	/// <returns>ずらしたあとの範囲</returns>
	public static RectInt32 ClampToWorkArea(RectInt32 bounds, DisplayArea displayArea) {
		var workArea = displayArea.WorkArea;
		return new RectInt32(
			WindowSizeCalculator.ClampPosition(bounds.X, bounds.Width, workArea.X, workArea.Width),
			WindowSizeCalculator.ClampPosition(bounds.Y, bounds.Height, workArea.Y, workArea.Height),
			bounds.Width,
			bounds.Height);
	}

	/// <summary>
	/// ウィンドウを指定した範囲に配置します。
	/// 拡大率の違うディスプレイへ移すと、移動に伴って大きさが自動で変わることがあるため、その場合は移動後にもう一度指定します。
	/// </summary>
	/// <param name="appWindow">対象のウィンドウ</param>
	/// <param name="bounds">配置する範囲（物理ピクセル）</param>
	public static void MoveAndResize(AppWindow appWindow, RectInt32 bounds) {
		appWindow.MoveAndResize(bounds);
		if (appWindow.Size.Width != bounds.Width || appWindow.Size.Height != bounds.Height) {
			appWindow.MoveAndResize(bounds);
		}
	}

	/// <summary>
	/// ディスプレイの DPI を取得する P/Invoke 定義。
	/// </summary>
	private static partial class NativeMethods {
		/// <summary>
		/// 拡大率の設定を反映した DPI を表す種別。
		/// </summary>
		public const int MDT_EFFECTIVE_DPI = 0;

		/// <summary>
		/// ディスプレイの DPI を取得します。成功した場合は 0 を返します。
		/// </summary>
		[LibraryImport("shcore.dll")]
		public static partial int GetDpiForMonitor(nint hMonitor, int dpiType, out uint dpiX, out uint dpiY);
	}
}