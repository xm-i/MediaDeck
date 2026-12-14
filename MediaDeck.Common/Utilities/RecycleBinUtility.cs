using System.Runtime.InteropServices;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// ファイルやフォルダを Windows のごみ箱へ移動するユーティリティクラス。
/// </summary>
public static class RecycleBinUtility {
	private const uint FO_DELETE = 0x0003;
	private const ushort FOF_NOCONFIRMATION = 0x0010;
	private const ushort FOF_ALLOWUNDO = 0x0040;
	private const ushort FOF_NOERRORUI = 0x0400;
	private const ushort FOF_WANTNUKEWARNING = 0x4000;

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHFILEOPSTRUCTW {
		public nint hwnd;
		public uint wFunc;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string pFrom;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string? pTo;

		public ushort fFlags;

		[MarshalAs(UnmanagedType.Bool)]
		public bool fAnyOperationsAborted;

		public nint hNameMappings;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string? lpszProgressTitle;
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

		// pFrom は NUL 区切りで、末尾を NUL 2 つで終える必要がある（マーシャリングで 1 つ付くため、ここでは 1 つ足す）
		var operation = new SHFILEOPSTRUCTW {
			hwnd = GetForegroundWindow(),
			wFunc = FO_DELETE,
			pFrom = string.Join('\0', paths) + '\0',
			fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_WANTNUKEWARNING,
		};
		return SHFileOperationW(ref operation);
	}
}