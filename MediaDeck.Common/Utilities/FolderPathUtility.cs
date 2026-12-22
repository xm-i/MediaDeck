namespace MediaDeck.Common.Utilities;

/// <summary>
/// フォルダのパスを DB のフォルダパスと比べるための共通処理です。
/// </summary>
public static class FolderPathUtility {
	/// <summary>
	/// ドライブだけを表すパス（<c>D:</c>）を、DB に保存されるドライブ直下のパス（<c>D:\</c>）にそろえます。
	/// </summary>
	/// <param name="folderPath">フォルダのパス。</param>
	/// <returns>そろえたパス。ドライブだけのパスでない場合は元のパス。</returns>
	public static string NormalizeDriveRoot(string folderPath) {
		return folderPath.Length == 2 && char.IsAsciiLetter(folderPath[0]) && folderPath[1] == ':'
			? $"{folderPath}{Path.DirectorySeparatorChar}"
			: folderPath;
	}

	/// <summary>
	/// 配下のフォルダのパスが必ず始まる文字列を取得します。
	/// ドライブ直下（<c>D:\</c>）のように末尾がすでに区切り文字の場合は、区切り文字を重ねません。
	/// </summary>
	/// <param name="folderPath">フォルダのパス。</param>
	/// <returns>区切り文字で終わる文字列。</returns>
	public static string GetDescendantPrefix(string folderPath) {
		return Path.EndsInDirectorySeparator(folderPath) ? folderPath : $"{folderPath}{Path.DirectorySeparatorChar}";
	}
}