using System.Text;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// ファイルのパスを、画像の読み込み元に渡す <c>file://</c> の URI にする共通処理です。
/// </summary>
public static class FileUriUtility {
	/// <summary>
	/// URI の区切りやエスケープの始まりとして読まれるか、URI に使えない ASCII の文字。
	/// </summary>
	private const string EscapedCharacters = " \"#%<>?[]^`{|}";

	/// <summary>
	/// ファイルのパスを <c>file://</c> の URI にします。
	/// </summary>
	/// <remarks>
	/// 日本語などの ASCII 以外の文字は、エスケープせずそのまま残します。
	/// <see cref="Uri.AbsoluteUri"/> のようにエスケープすると、WinUI の <c>BitmapImage</c> がファイルを開けないためです。
	/// </remarks>
	/// <param name="filePath">ファイルの絶対パス。</param>
	/// <param name="refreshTicks">同じパスの画像を読み込み直すために付ける、更新した時刻。付けない場合は <c>null</c>。</param>
	/// <returns>URI。</returns>
	public static string ToFileUri(string filePath, long? refreshTicks = null) {
		var path = filePath.Replace('\\', '/');
		// ネットワークの共有（\\server\share）は、サーバー名が URI のホストになる
		var builder = new StringBuilder(path.StartsWith("//", StringComparison.Ordinal) ? "file:" : "file:///");
		foreach (var character in path) {
			if (EscapedCharacters.Contains(character)) {
				builder.Append(Uri.HexEscape(character));
			} else {
				builder.Append(character);
			}
		}
		if (refreshTicks is { } ticks) {
			builder.Append("?refresh=").Append(ticks);
		}
		return builder.ToString();
	}
}