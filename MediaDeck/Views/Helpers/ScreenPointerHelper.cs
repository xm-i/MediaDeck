using System.Runtime.InteropServices;
using Windows.Graphics;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 画面上のポインターの位置と、その位置にあるウィンドウを取得するヘルパークラス。
/// ドラッグ＆ドロップの終了後など、ポインターのイベントから位置を受け取れない場面で使う。
/// </summary>
public static partial class ScreenPointerHelper {
	/// <summary>
	/// 画面上のポインターの位置（物理ピクセル）を取得します。
	/// </summary>
	/// <returns>ポインターの位置。取得できない場合は <c>null</c>。</returns>
	public static PointInt32? GetPosition() {
		return NativeMethods.GetCursorPos(out var point) ? new PointInt32(point.X, point.Y) : null;
	}

	/// <summary>
	/// 画面上の位置に見えている最上位のウィンドウを取得します。
	/// </summary>
	/// <param name="screenPoint">画面上の位置（物理ピクセル）。</param>
	/// <returns>ウィンドウのハンドル。ウィンドウがない場合は 0。</returns>
	public static nint GetTopLevelWindowAt(PointInt32 screenPoint) {
		var window = NativeMethods.WindowFromPoint(new NativeMethods.NativePoint(screenPoint.X, screenPoint.Y));
		return window == 0 ? 0 : NativeMethods.GetAncestor(window, NativeMethods.GA_ROOT);
	}

	/// <summary>
	/// ポインターの位置とウィンドウを取得する P/Invoke 定義。
	/// </summary>
	private static partial class NativeMethods {
		/// <summary>
		/// 親をたどった最上位のウィンドウを表す種別。
		/// </summary>
		public const uint GA_ROOT = 2;

		/// <summary>
		/// 画面上のポインターの位置を取得します。
		/// </summary>
		[LibraryImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool GetCursorPos(out NativePoint point);

		/// <summary>
		/// 画面上の位置にあるウィンドウを取得します。
		/// </summary>
		[LibraryImport("user32.dll")]
		public static partial nint WindowFromPoint(NativePoint point);

		/// <summary>
		/// ウィンドウの親や最上位のウィンドウを取得します。
		/// </summary>
		[LibraryImport("user32.dll")]
		public static partial nint GetAncestor(nint hWnd, uint flags);

		/// <summary>
		/// Win32 の POINT 構造体。
		/// </summary>
		/// <param name="x">横位置</param>
		/// <param name="y">縦位置</param>
		[StructLayout(LayoutKind.Sequential)]
		public readonly struct NativePoint(int x, int y) {
			/// <summary>
			/// 横位置
			/// </summary>
			public readonly int X = x;

			/// <summary>
			/// 縦位置
			/// </summary>
			public readonly int Y = y;
		}
	}
}