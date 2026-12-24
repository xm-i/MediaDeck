using System.Text.RegularExpressions;

namespace MediaDeck.Core.Services.Logging;

/// <summary>
/// ログなどのテキストからユーザー名を伏せるためのヘルパー。
/// フィードバック送信やログのコピーなど、テキストをアプリの外へ出す前に使う。
/// </summary>
public static partial class UserInformationMasker {
	/// <summary>
	/// ユーザープロファイルのパスを置き換える文字列
	/// </summary>
	public const string UserProfilePlaceholder = "%USERPROFILE%";

	/// <summary>
	/// テキスト中のユーザープロファイルのパスと、"Users" 配下のユーザー名を伏せます。
	/// </summary>
	/// <param name="text">対象のテキスト</param>
	/// <param name="userProfilePath">ユーザープロファイルのパス（例: C:\Users\name）。空の場合は置き換えない</param>
	/// <returns>伏せたテキスト</returns>
	public static string Mask(string text, string? userProfilePath) {
		if (string.IsNullOrEmpty(text)) {
			return text;
		}
		if (!string.IsNullOrWhiteSpace(userProfilePath)) {
			// OS に関係なく Windows 形式のパスも扱えるよう、区切り文字は両方とも取り除く
			var trimmed = userProfilePath.TrimEnd('\\', '/');
			if (trimmed.Length > 0) {
				text = text.Replace(trimmed, UserProfilePlaceholder, StringComparison.OrdinalIgnoreCase);
			}
		}
		// プロファイル以外の場所（別ドライブの Users フォルダーなど）に現れるユーザー名も伏せる
		return UsersFolderRegex().Replace(text, "$1***");
	}

	/// <summary>
	/// 現在のユーザーのプロファイルのパスを使って、テキスト中のユーザー名を伏せます。
	/// </summary>
	/// <param name="text">対象のテキスト</param>
	/// <returns>伏せたテキスト</returns>
	public static string MaskForCurrentUser(string text) {
		return Mask(text, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
	}

	[GeneratedRegex(@"([\\/]Users[\\/])[^\\/:*?""<>|\r\n]+", RegexOptions.IgnoreCase)]
	private static partial Regex UsersFolderRegex();
}