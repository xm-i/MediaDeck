using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// シェル連携機能を提供するユーティリティクラス
/// </summary>
public static class ShellUtility {
	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool ShellExecuteExW(ref SHELLEXECUTEINFOW lpExecInfo);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHELLEXECUTEINFOW {
		public int cbSize;
		public uint fMask;
		public nint hwnd;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string lpVerb;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string lpFile;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string? lpParameters;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string? lpDirectory;

		public int nShow;
		public nint hInstApp;
		public nint lpIDList;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string? lpClass;

		public nint hkeyClass;
		public uint dwHotKey;
		public nint hIcon;
		public nint hProcess;
	}

	private const int SW_SHOWNORMAL = 1;

	/// <summary>
	/// Explorerでファイルを選択した状態で表示します
	/// </summary>
	/// <param name="filePath">選択するファイルのフルパス</param>
	public static void ShowInExplorer(string filePath) {
		if (string.IsNullOrEmpty(filePath)) {
			return;
		}

		var psi = CreateShowInExplorerStartInfo(filePath);
		using var p = Process.Start(psi);
	}

	/// <summary>
	/// 指定されたフォルダをエクスプローラーで開きます。
	/// フォルダパスが無効・相対パス・存在しない場合は何もせず <c>false</c> を返します。
	/// </summary>
	/// <param name="folderPath">開く対象フォルダのフルパス。</param>
	/// <returns>起動に成功した場合は <c>true</c>。</returns>
	public static bool OpenFolderInExplorer(string? folderPath) {
		var normalizedPath = NormalizeFolderPathForExplorer(folderPath);
		if (normalizedPath is null || !Path.IsPathFullyQualified(normalizedPath) || !Directory.Exists(normalizedPath)) {
			return false;
		}

		return ShellExecute(normalizedPath);
	}

	/// <summary>
	/// フォルダパスをエクスプローラーで開くための形式へ正規化します。
	/// 空文字列・空白のみ・区切り文字のみのパスは <c>null</c> を返し、
	/// ドライブ文字とコロンのみ（例: <c>"C:"</c>）の場合は末尾にディレクトリ区切り文字を補完します。
	/// </summary>
	/// <param name="folderPath">正規化対象のフォルダパス。</param>
	/// <returns>正規化後のフォルダパス。開けないパスの場合は <c>null</c>。</returns>
	public static string? NormalizeFolderPathForExplorer(string? folderPath) {
		if (string.IsNullOrWhiteSpace(folderPath)) {
			return null;
		}

		var onlySeparators = true;
		foreach (var ch in folderPath) {
			if (ch is not ('\\' or '/')) {
				onlySeparators = false;
				break;
			}
		}
		if (onlySeparators) {
			return null;
		}

		if (folderPath.Length == 2 && char.IsAsciiLetter(folderPath[0]) && folderPath[1] == ':') {
			return $"{folderPath}{Path.DirectorySeparatorChar}";
		}

		return folderPath;
	}

	/// <summary>
	/// Explorerでファイルを選択表示するための <see cref="ProcessStartInfo"/> を生成します。
	/// </summary>
	/// <param name="filePath">選択するファイルのフルパス。</param>
	/// <returns>構成済みの <see cref="ProcessStartInfo"/>。</returns>
	internal static ProcessStartInfo CreateShowInExplorerStartInfo(string filePath) {
		var explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
		return new ProcessStartInfo {
			FileName = explorerPath,
			Arguments = $"/select,\"{filePath}\"",
			UseShellExecute = false
		};
	}

	/// <summary>
	/// 現在のフォアグラウンドウィンドウと同じモニターでファイルを開きます。
	/// 開けなかった場合（ファイルが存在しない、関連付けがない、利用者がキャンセルした等）は、
	/// シェル自身がエラー表示を行ったうえで <c>false</c> を返します。例外は送出しません。
	/// </summary>
	/// <param name="filePath">開く対象のファイルパス</param>
	/// <param name="arguments">プログラムに渡す引数。nullの場合はファイル単体として開きます</param>
	/// <returns>起動に成功した場合は <c>true</c>。</returns>
	public static bool ShellExecute(string filePath, string? arguments = null) {
		if (string.IsNullOrEmpty(filePath)) {
			return false;
		}

		var hwnd = GetForegroundWindow();

		var info = new SHELLEXECUTEINFOW {
			cbSize = Marshal.SizeOf<SHELLEXECUTEINFOW>(),
			hwnd = hwnd,
			lpVerb = "open",
			lpFile = filePath,
			lpParameters = arguments,
			nShow = SW_SHOWNORMAL
		};

		// 以前は失敗時に UseShellExecute=false の Process.Start へフォールバックしていたが、
		// 実行ファイル以外（画像・動画など）は開けずに Win32Exception となり、アプリが終了する原因になっていた。
		return ShellExecuteExW(ref info);
	}
}