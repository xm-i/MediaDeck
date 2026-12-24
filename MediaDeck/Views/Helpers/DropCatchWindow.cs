using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.UI.Windowing;
using Serilog;
using Windows.Graphics;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ドラッグしているものを、デスクトップや他のアプリの上でも受け取れるようにするための、画面全体を覆う見えないウィンドウ。
/// カーソルに禁止マークが付くかどうかは落とす先のウィンドウが決めるため、ドラッグ中だけこのウィンドウに代わりに答えさせる。
/// </summary>
/// <remarks>
/// 見えないまま残ると画面全体のクリックを奪ってしまうため、ドラッグの終了を知らされなくても、ドラッグ中には届かないはずのマウスの操作が届いたら自分で閉じる。
/// タスクバーは覆わない（ドラッグしたままタスクバーのボタンに重ねて、ウィンドウを切り替えられるようにするため）。
/// </remarks>
internal sealed partial class DropCatchWindow : IDisposable {
	private const nuint SubclassId = 1;

	private readonly Func<RectInt32?> _getExcludedArea;
	private readonly Func<PointInt32, bool> _canDrop;
	private readonly Action _dragLeft;
	private readonly Action<PointInt32> _dropped;

	/// <summary>
	/// ネイティブ側から呼ばれるデリゲート。回収されないよう、ウィンドウを閉じるまで保持する。
	/// </summary>
	private readonly NativeMethods.SubclassProc _windowProc;

	/// <summary>
	/// ウィンドウの左上の画面上の位置（物理ピクセル）。
	/// </summary>
	private readonly PointInt32 _origin;

	private RectInt32? _excludedArea;
	private nint _handle;

	/// <summary>
	/// 位置の判定で、このウィンドウをないものとして扱うかどうか。
	/// </summary>
	private bool _isHitTestTransparent;

	/// <summary>
	/// <see cref="DropCatchWindow"/> クラスの新しいインスタンスを初期化し、画面に出します。UI スレッドで呼び出してください。
	/// 作成できなかった場合は、何も受け取らないだけで、ドラッグはそのまま続けられます。
	/// </summary>
	/// <param name="getExcludedArea">覆わない範囲（画面上の物理ピクセル）を返す処理。ドラッグ中に変わっても追従できるよう、ドラッグが重なるたびに呼ぶ。</param>
	/// <param name="canDrop">画面上の位置（物理ピクセル）に落とせるかどうかを返す処理。この処理の間は、画面上の位置からウィンドウを調べても、このウィンドウは見つからない。</param>
	/// <param name="dragLeft">ドラッグがこのウィンドウから離れたか、終わったときの処理。</param>
	/// <param name="dropped">画面上の位置（物理ピクセル）に落とされたときの処理。</param>
	public DropCatchWindow(Func<RectInt32?> getExcludedArea, Func<PointInt32, bool> canDrop, Action dragLeft, Action<PointInt32> dropped) {
		this._getExcludedArea = getExcludedArea;
		this._canDrop = canDrop;
		this._dragLeft = dragLeft;
		this._dropped = dropped;
		this._windowProc = this.OnWindowMessage;
		this._origin = new PointInt32(
			NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN),
			NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN));
		this.Show();
	}

	/// <summary>
	/// ウィンドウを閉じます。
	/// </summary>
	public void Dispose() {
		if (this._handle == 0) {
			return;
		}
		var handle = this._handle;
		this._handle = 0;
		_ = NativeMethods.RevokeDragDrop(handle);
		NativeMethods.RemoveWindowSubclass(handle, this._windowProc, SubclassId);
		NativeMethods.DestroyWindow(handle);
	}

	/// <summary>
	/// ウィンドウを作り、ドロップを受け取れるようにしてから画面に出します。
	/// </summary>
	private void Show() {
		// 描画先を持たないウィンドウ（NOREDIRECTIONBITMAP）にして、何も表示せず、画面の大きさ分のメモリも使わないようにする
		this._handle = NativeMethods.CreateWindowEx(
			NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_NOREDIRECTIONBITMAP,
			"STATIC",
			null,
			NativeMethods.WS_POPUP,
			this._origin.X,
			this._origin.Y,
			NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN),
			NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN),
			0,
			0,
			0,
			0);
		if (this._handle == 0) {
			Log.Warning("ドロップを受け取るウィンドウを作成できませんでした。");
			return;
		}
		var result = NativeMethods.RegisterDragDrop(this._handle, new DropTarget(this));
		if (result != 0 || !NativeMethods.SetWindowSubclass(this._handle, this._windowProc, SubclassId, 0)) {
			Log.Warning("ドロップを受け取るウィンドウを準備できませんでした。Result=0x{Result:X8}", result);
			this.Dispose();
			return;
		}

		this._excludedArea = this._getExcludedArea();
		this.ApplyRegion();
		NativeMethods.ShowWindow(this._handle, NativeMethods.SW_SHOWNOACTIVATE);
	}

	/// <summary>
	/// 覆う範囲を、各ディスプレイの作業領域から覆わない範囲を除いたものにします。
	/// </summary>
	private void ApplyRegion() {
		var region = NativeMethods.CreateRectRgn(0, 0, 0, 0);
		var displayAreas = DisplayArea.FindAll();
		// DisplayArea の一覧は foreach で列挙すると例外になるため、番号で取り出す
		for (var i = 0; i < displayAreas.Count; i++) {
			this.CombineRegion(region, displayAreas[i].WorkArea, NativeMethods.RGN_OR);
		}
		if (this._excludedArea is { } excludedArea) {
			this.CombineRegion(region, excludedArea, NativeMethods.RGN_DIFF);
		}
		// 設定できた場合、region は OS が管理する
		if (NativeMethods.SetWindowRgn(this._handle, region, false) == 0) {
			NativeMethods.DeleteObject(region);
		}
	}

	/// <summary>
	/// 範囲を合成します。
	/// </summary>
	/// <param name="region">合成先。</param>
	/// <param name="area">合成する画面上の範囲（物理ピクセル）。</param>
	/// <param name="mode">合成の方法。</param>
	private void CombineRegion(nint region, RectInt32 area, int mode) {
		var left = area.X - this._origin.X;
		var top = area.Y - this._origin.Y;
		var source = NativeMethods.CreateRectRgn(left, top, left + area.Width, top + area.Height);
		_ = NativeMethods.CombineRgn(region, region, source, mode);
		NativeMethods.DeleteObject(source);
	}

	/// <summary>
	/// ドラッグが重なっている位置に落とせるかどうかを判定します。
	/// </summary>
	/// <param name="point">画面上の位置（物理ピクセル）。</param>
	/// <returns>落とせる場合は <c>true</c>。</returns>
	private bool OnDragOver(PointInt32 point) {
		var excludedArea = this._getExcludedArea();
		if (excludedArea != this._excludedArea) {
			this._excludedArea = excludedArea;
			this.ApplyRegion();
		}
		this._isHitTestTransparent = true;
		try {
			return this._canDrop(point);
		} finally {
			this._isHitTestTransparent = false;
		}
	}

	/// <summary>
	/// 位置の判定に答え、ドラッグが終わったあとの操作が届いた場合はウィンドウを閉じます。
	/// </summary>
	private nint OnWindowMessage(nint hWnd, uint message, nint wParam, nint lParam, nuint subclassId, nuint refData) {
		switch (message) {
			case NativeMethods.WM_NCHITTEST:
				return this._isHitTestTransparent ? NativeMethods.HTTRANSPARENT : NativeMethods.HTCLIENT;
			case NativeMethods.WM_MOUSEMOVE when (wParam & NativeMethods.MK_BUTTONS) == 0:
			case NativeMethods.WM_LBUTTONDOWN:
			case NativeMethods.WM_RBUTTONDOWN:
				// ドラッグ中のマウスの操作はドラッグ元に届くため、ここに届くのはドラッグが終わったあとだけ
				this.Dispose();
				return 0;
			default:
				return NativeMethods.DefSubclassProc(hWnd, message, wParam, lParam);
		}
	}

	/// <summary>
	/// OLE のドロップ先（IDropTarget）のインターフェース。
	/// </summary>
	[GeneratedComInterface]
	[Guid("00000122-0000-0000-C000-000000000046")]
	internal partial interface IDropTarget {
		/// <summary>
		/// ドラッグがウィンドウに入ったときに呼ばれます。
		/// </summary>
		public void DragEnter(nint dataObject, uint keyState, NativePoint point, ref uint effect);

		/// <summary>
		/// ドラッグがウィンドウの上にある間、繰り返し呼ばれます。
		/// </summary>
		public void DragOver(uint keyState, NativePoint point, ref uint effect);

		/// <summary>
		/// ドラッグがウィンドウから離れたか、中止されたときに呼ばれます。
		/// </summary>
		public void DragLeave();

		/// <summary>
		/// ウィンドウの上で落とされたときに呼ばれます。
		/// </summary>
		public void Drop(nint dataObject, uint keyState, NativePoint point, ref uint effect);
	}

	/// <summary>
	/// OLE からの通知を <see cref="DropCatchWindow"/> に伝えるドロップ先。
	/// </summary>
	/// <param name="owner">通知を伝えるウィンドウ。</param>
	[GeneratedComClass]
	internal sealed partial class DropTarget(DropCatchWindow owner) : IDropTarget {
		/// <inheritdoc />
		public void DragEnter(nint dataObject, uint keyState, NativePoint point, ref uint effect) {
			this.DragOver(keyState, point, ref effect);
		}

		/// <inheritdoc />
		public void DragOver(uint keyState, NativePoint point, ref uint effect) {
			effect = owner.OnDragOver(new PointInt32(point.X, point.Y)) ? NativeMethods.DROPEFFECT_MOVE : NativeMethods.DROPEFFECT_NONE;
		}

		/// <inheritdoc />
		public void DragLeave() {
			owner._dragLeft();
		}

		/// <inheritdoc />
		public void Drop(nint dataObject, uint keyState, NativePoint point, ref uint effect) {
			this.DragOver(keyState, point, ref effect);
			owner._dragLeft();
			if (effect == NativeMethods.DROPEFFECT_MOVE) {
				owner._dropped(new PointInt32(point.X, point.Y));
			}
		}
	}

	/// <summary>
	/// Win32 の POINTL 構造体。
	/// </summary>
	/// <param name="x">横位置</param>
	/// <param name="y">縦位置</param>
	[StructLayout(LayoutKind.Sequential)]
	internal readonly struct NativePoint(int x, int y) {
		/// <summary>
		/// 横位置
		/// </summary>
		public readonly int X = x;

		/// <summary>
		/// 縦位置
		/// </summary>
		public readonly int Y = y;
	}

	/// <summary>
	/// ウィンドウの作成とドロップの受け取りに使う P/Invoke 定義。
	/// </summary>
	private static partial class NativeMethods {
		/// <summary>落とせない。</summary>
		public const uint DROPEFFECT_NONE = 0;

		/// <summary>落とすと移動する。</summary>
		public const uint DROPEFFECT_MOVE = 2;

		/// <summary>すべてのディスプレイを合わせた範囲の左端。</summary>
		public const int SM_XVIRTUALSCREEN = 76;

		/// <summary>すべてのディスプレイを合わせた範囲の上端。</summary>
		public const int SM_YVIRTUALSCREEN = 77;

		/// <summary>すべてのディスプレイを合わせた範囲の幅。</summary>
		public const int SM_CXVIRTUALSCREEN = 78;

		/// <summary>すべてのディスプレイを合わせた範囲の高さ。</summary>
		public const int SM_CYVIRTUALSCREEN = 79;

		/// <summary>枠のないウィンドウ。</summary>
		public const uint WS_POPUP = 0x80000000;

		/// <summary>常に手前に表示する。</summary>
		public const uint WS_EX_TOPMOST = 0x00000008;

		/// <summary>タスクバーと Alt+Tab に出さない。</summary>
		public const uint WS_EX_TOOLWINDOW = 0x00000080;

		/// <summary>描画先を持たない。</summary>
		public const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000;

		/// <summary>前面のウィンドウを切り替えない。</summary>
		public const uint WS_EX_NOACTIVATE = 0x08000000;

		/// <summary>前面のウィンドウを切り替えずに表示する。</summary>
		public const int SW_SHOWNOACTIVATE = 4;

		/// <summary>範囲を足し合わせる。</summary>
		public const int RGN_OR = 2;

		/// <summary>範囲を取り除く。</summary>
		public const int RGN_DIFF = 4;

		/// <summary>位置の判定を求めるメッセージ。</summary>
		public const uint WM_NCHITTEST = 0x0084;

		/// <summary>マウスが動いたことを知らせるメッセージ。</summary>
		public const uint WM_MOUSEMOVE = 0x0200;

		/// <summary>左ボタンが押されたことを知らせるメッセージ。</summary>
		public const uint WM_LBUTTONDOWN = 0x0201;

		/// <summary>右ボタンが押されたことを知らせるメッセージ。</summary>
		public const uint WM_RBUTTONDOWN = 0x0204;

		/// <summary>左右どちらかのボタンが押されていることを表すフラグ。</summary>
		public const nint MK_BUTTONS = 0x0003;

		/// <summary>ウィンドウの中身の上。</summary>
		public const nint HTCLIENT = 1;

		/// <summary>このウィンドウを飛ばして、下のウィンドウを調べる。</summary>
		public const nint HTTRANSPARENT = -1;

		/// <summary>
		/// ウィンドウのメッセージを受け取る処理。
		/// </summary>
		public delegate nint SubclassProc(nint hWnd, uint message, nint wParam, nint lParam, nuint subclassId, nuint refData);

		/// <summary>
		/// ウィンドウを作成します。
		/// </summary>
		[LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
		public static partial nint CreateWindowEx(uint exStyle, string className, string? windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

		/// <summary>
		/// ウィンドウを破棄します。
		/// </summary>
		[LibraryImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool DestroyWindow(nint hWnd);

		/// <summary>
		/// ウィンドウの表示状態を変えます。
		/// </summary>
		[LibraryImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool ShowWindow(nint hWnd, int command);

		/// <summary>
		/// ウィンドウのメッセージを受け取れるようにします。
		/// </summary>
		[LibraryImport("comctl32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool SetWindowSubclass(nint hWnd, SubclassProc proc, nuint subclassId, nuint refData);

		/// <summary>
		/// ウィンドウのメッセージを受け取るのをやめます。
		/// </summary>
		[LibraryImport("comctl32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool RemoveWindowSubclass(nint hWnd, SubclassProc proc, nuint subclassId);

		/// <summary>
		/// メッセージを元の処理に渡します。
		/// </summary>
		[LibraryImport("comctl32.dll")]
		public static partial nint DefSubclassProc(nint hWnd, uint message, nint wParam, nint lParam);

		/// <summary>
		/// ウィンドウの形を設定します。失敗した場合は 0 を返します。
		/// </summary>
		[LibraryImport("user32.dll")]
		public static partial int SetWindowRgn(nint hWnd, nint region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

		/// <summary>
		/// システムの設定値を取得します。
		/// </summary>
		[LibraryImport("user32.dll")]
		public static partial int GetSystemMetrics(int index);

		/// <summary>
		/// 長方形の範囲を作成します。
		/// </summary>
		[LibraryImport("gdi32.dll")]
		public static partial nint CreateRectRgn(int left, int top, int right, int bottom);

		/// <summary>
		/// 範囲を合成します。
		/// </summary>
		[LibraryImport("gdi32.dll")]
		public static partial int CombineRgn(nint destination, nint source1, nint source2, int mode);

		/// <summary>
		/// 範囲などの GDI オブジェクトを破棄します。
		/// </summary>
		[LibraryImport("gdi32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool DeleteObject(nint handle);

		/// <summary>
		/// ウィンドウをドロップ先として登録します。成功した場合は 0 を返します。
		/// </summary>
		[LibraryImport("ole32.dll")]
		public static partial int RegisterDragDrop(nint hWnd, IDropTarget dropTarget);

		/// <summary>
		/// ドロップ先の登録を解除します。成功した場合は 0 を返します。
		/// </summary>
		[LibraryImport("ole32.dll")]
		public static partial int RevokeDragDrop(nint hWnd);
	}
}