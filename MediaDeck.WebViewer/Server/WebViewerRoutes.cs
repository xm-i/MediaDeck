using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// Web サーバーのパスと、認証なしで受け付けるパスの判定
/// </summary>
internal static class WebViewerRoutes {
	/// <summary>
	/// 画面の文言を返す API のパス
	/// </summary>
	public const string StringsPath = "/api/strings";

	/// <summary>
	/// PIN でログインする API のパス
	/// </summary>
	public const string LoginPath = "/api/login";

	/// <summary>
	/// ログイン済みかどうかを確認する API のパス
	/// </summary>
	public const string SessionPath = "/api/session";

	/// <summary>
	/// メディアアイテムの API のパス
	/// </summary>
	public const string ItemsPath = "/api/items";

	/// <summary>
	/// ファイルそのものを返す API の末尾のパス
	/// </summary>
	public const string FileSegment = "file";

	/// <summary>
	/// QR コードの URL でアクセストークンを渡すクエリ文字列の名前
	/// </summary>
	public const string TokenQueryName = "token";

	/// <summary>
	/// 外部プレイヤー向け URL でファイルごとの署名を渡すクエリ文字列の名前
	/// </summary>
	public const string SignatureQueryName = "sig";

	/// <summary>
	/// 認証なしで受け付けるパス（画面の表示とログインに必要なもの）
	/// </summary>
	private static readonly HashSet<string> PublicPaths = new(
		WebViewerStaticAssets.RequestPaths.Append(StringsPath).Append(LoginPath),
		StringComparer.Ordinal);

	/// <summary>
	/// 認証なしで受け付けるパスかどうかを判定します。
	/// </summary>
	/// <param name="path">要求されたパス</param>
	/// <returns>認証なしで受け付ける場合は true</returns>
	public static bool IsPublicPath(PathString path) {
		return path.HasValue && PublicPaths.Contains(path.Value!);
	}

	/// <summary>
	/// ファイルそのものを返す API（/api/items/{id}/file）のパスであれば、メディアアイテム ID を取り出します。
	/// </summary>
	/// <param name="path">要求されたパス</param>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <returns>該当するパスであれば true</returns>
	public static bool TryParseItemFilePath(PathString path, out long mediaItemId) {
		mediaItemId = 0;
		if (!path.StartsWithSegments(ItemsPath, StringComparison.Ordinal, out var remaining) || !remaining.HasValue) {
			return false;
		}
		var segments = remaining.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);
		return segments.Length == 2
			&& segments[1] == FileSegment
			&& long.TryParse(segments[0], NumberStyles.None, CultureInfo.InvariantCulture, out mediaItemId);
	}

	/// <summary>
	/// 外部プレイヤー向けの、署名付きのファイルのパスを生成します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <param name="signature">ファイルごとの署名</param>
	/// <returns>パスとクエリ文字列</returns>
	public static string CreateSignedFilePath(long mediaItemId, string signature) {
		return string.Create(CultureInfo.InvariantCulture, $"{ItemsPath}/{mediaItemId}/{FileSegment}?{SignatureQueryName}={Uri.EscapeDataString(signature)}");
	}
}