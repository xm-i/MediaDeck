using System.Runtime.InteropServices;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// ファイルやフォルダを Windows のごみ箱へ移動するユーティリティクラス。
/// </summary>
public static partial class RecycleBinUtility {
	private const uint FO_DELETE = 0x0003;
	private const ushort FOF_NOCONFIRMATION = 0x0010;
	private const ushort FOF_ALLOWUNDO = 0x0040;
	private const ushort FOF_NOERRORUI = 0x0400;
	private const ushort FOF_WANTNUKEWARNING = 0x4000;

	[LibraryImport("user32.dll")]
	private static partial nint GetForegroundWindow();

	// LibraryImport は A/W サフィックスを自動補完しないため、Unicode 版のエクスポート名をそのまま使う
	[LibraryImport("shell32.dll")]
	private static partial int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);

	/// <summary>
	/// SHFileOperationW に渡す構造体。ソース生成のマーシャリングで扱えるよう、文字列はポインター、BOOL は int で持つ。
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	private struct SHFILEOPSTRUCTW {
		public nint hwnd;
		public uint wFunc;
		public nint pFrom;
		public nint pTo;
		public ushort fFlags;
		public int fAnyOperationsAborted;
		public nint hNameMappings;
		public nint lpszProgressTitle;
	}

	/// <summary>
	/// 指定したファイル・フォルダをまとめてごみ箱へ移動します。
	/// 確認は呼び出し側で済ませる前提のため、シェルの確認ダイアログは出しません。
	/// ただし、ネットワークドライブなどごみ箱へ送れない場所のものは完全に削除されてしまうため、
	/// その場合だけシェルの警告を出し、利用者が完全な削除を選べるようにします（エクスプローラーと同じ動作）。
	/// </summary>
	/// <param name="paths">移動するファイル・フォルダのフルパス一覧。</param>
	/// <returns>シェルの戻り値。0 は成功を表します。個々の成否は呼び出し側でパスの存在を確認してください。</returns>
	public static int MoveToRecycleBin(IReadOnlyCollection<string> paths) {
		ArgumentNullException.ThrowIfNull(paths);
		if (paths.Count == 0) {
			return 0;
		}

		// pFrom は NUL 区切りで、末尾を NUL 2 つで終える必要がある（StringToHGlobalUni が 1 つ付けるため、ここでは 1 つ足す）
		var from = Marshal.StringToHGlobalUni(string.Join('\0', paths) + '\0');
		try {
			var operation = new SHFILEOPSTRUCTW {
				hwnd = GetForegroundWindow(),
				wFunc = FO_DELETE,
				pFrom = from,
				fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_WANTNUKEWARNING,
			};
			return SHFileOperationW(ref operation);
		} finally {
			Marshal.FreeHGlobal(from);
		}
	}
}