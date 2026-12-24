using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace MediaDeck.Services;

/// <summary>
/// Windows のシャットダウン・サインアウト（OS によるアプリの終了要求を含む）を検知するためのウィンドウフックです。
/// WinUI 3 はこの通知をイベントとして公開していないため、ウィンドウメッセージを直接監視します。
/// </summary>
internal static partial class SessionEndingHook {
	/// <summary>
	/// セッションの終了が確定したことを知らせるメッセージ（WM_ENDSESSION）
	/// </summary>
	private const uint EndSessionMessage = 0x0016;

	/// <summary>
	/// ウィンドウが破棄されるときの最後のメッセージ（WM_NCDESTROY）
	/// </summary>
	private const uint NonClientDestroyMessage = 0x0082;

	private const nuint SubclassId = 1;

	/// <summary>
	/// ネイティブ側から呼ばれるデリゲート。回収されないよう、ウィンドウが破棄されるまで保持する
	/// </summary>
	private static readonly Dictionary<nint, SubclassProc> Procs = [];

	private delegate nint SubclassProc(nint hWnd, uint message, nint wParam, nint lParam, nuint subclassId, nuint refData);

	/// <summary>
	/// ウィンドウにフックを設定します。UI スレッドで呼び出してください。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="onSessionEnding">セッションの終了が確定したときに UI スレッドで呼ぶ処理。戻るとプロセスが終了させられるため、同期的に完了させる</param>
	public static void Attach(Window window, Action onSessionEnding) {
		var handle = WindowNative.GetWindowHandle(window);
		SubclassProc proc = (hWnd, message, wParam, lParam, subclassId, _) => {
			if (message == EndSessionMessage && wParam != 0) {
				onSessionEnding();
			} else if (message == NonClientDestroyMessage) {
				RemoveWindowSubclass(hWnd, Procs[hWnd], subclassId);
				Procs.Remove(hWnd);
			}
			return DefSubclassProc(hWnd, message, wParam, lParam);
		};
		if (SetWindowSubclass(handle, proc, SubclassId, 0)) {
			Procs[handle] = proc;
		}
	}

	[LibraryImport("comctl32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetWindowSubclass(nint hWnd, SubclassProc proc, nuint subclassId, nuint refData);

	[LibraryImport("comctl32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool RemoveWindowSubclass(nint hWnd, SubclassProc proc, nuint subclassId);

	[LibraryImport("comctl32.dll")]
	private static partial nint DefSubclassProc(nint hWnd, uint message, nint wParam, nint lParam);
}