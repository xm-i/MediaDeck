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
	/// 検索欄に出すタグとフォルダーの候補を返す API のパス
	/// </summary>
	public const string SuggestPath = "/api/suggest";

	/// <summary>
	/// タグの一覧を返す API のパス
	/// </summary>
	public const string TagsPath = "/api/tags";

	/// <summary>
	/// フォルダーの一覧を返す API のパス
	/// </summary>
	public const string FoldersPath = "/api/folders";

	/// <summary>
	/// アルバムの一覧を返す API のパス
	/// </summary>
	public const string AlbumsPath = "/api/albums";

	/// <summary>
	/// アプリ本体で保存したフィルターの一覧を返す API のパス
	/// </summary>
	public const string FiltersPath = "/api/filters";

	/// <summary>
	/// 画面で選べる並べ替えの条件を返す API のパス
	/// </summary>
	public const string SortsPath = "/api/sorts";

	/// <summary>
	/// ファイルそのものを返す API の末尾のパス
	/// </summary>
	public const string FileSegment = "file";

	/// <summary>
	/// 動画の再生位置を取得・記録する API の末尾のパス
	/// </summary>
	public const string PlaybackSegment = "playback";

	/// <summary>
	/// ファイルを開いたことを記録する API の末尾のパス
	/// </summary>
	public const string ViewSegment = "view";

	/// <summary>
	/// ページ数とページの画像を返す API の末尾のパス
	/// </summary>
	public const string PagesSegment = "pages";

	/// <summary>
	/// 変換しながら再生する動画（HLS）の API のパス（/api/items/{id}/ の後ろ）
	/// </summary>
	public const string HlsSegment = "hls";

	/// <summary>
	/// HLS のプレイリストのファイル名
	/// </summary>
	public const string HlsPlaylistFileName = "index.m3u8";

	/// <summary>
	/// HLS のセグメントのファイルの拡張子
	/// </summary>
	public const string HlsSegmentExtension = ".ts";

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
	/// 署名だけで受け付けるパス（ファイルそのもの /api/items/{id}/file、HLS のプレイリスト /api/items/{id}/hls/index.m3u8、
	/// HLS のセグメント /api/items/{id}/hls/{n}.ts）であれば、メディアアイテム ID を取り出します。
	/// </summary>
	/// <param name="path">要求されたパス</param>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <returns>該当するパスであれば true</returns>
	public static bool TryParseSignedItemPath(PathString path, out long mediaItemId) {
		mediaItemId = 0;
		if (!path.StartsWithSegments(ItemsPath, StringComparison.Ordinal, out var remaining) || !remaining.HasValue) {
			return false;
		}
		var segments = remaining.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);
		var isSignedPath = segments switch {
			[_, FileSegment] => true,
			[_, HlsSegment, var fileName] => fileName == HlsPlaylistFileName || TryParseHlsSegmentFileName(fileName, out _),
			_ => false
		};
		return isSignedPath && long.TryParse(segments[0], NumberStyles.None, CultureInfo.InvariantCulture, out mediaItemId);
	}

	/// <summary>
	/// HLS のセグメントのファイル名（{n}.ts）から番号を取り出します。
	/// </summary>
	/// <param name="fileName">ファイル名</param>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <returns>取り出せた場合は true</returns>
	public static bool TryParseHlsSegmentFileName(string fileName, out int segmentIndex) {
		segmentIndex = 0;
		return fileName.EndsWith(HlsSegmentExtension, StringComparison.Ordinal)
			&& int.TryParse(fileName.AsSpan(0, fileName.Length - HlsSegmentExtension.Length), NumberStyles.None, CultureInfo.InvariantCulture, out segmentIndex);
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

	/// <summary>
	/// 変換しながら再生する動画の、署名付きの HLS のプレイリストのパスを生成します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <param name="signature">ファイルごとの署名</param>
	/// <returns>パスとクエリ文字列</returns>
	public static string CreateSignedHlsPlaylistPath(long mediaItemId, string signature) {
		return string.Create(CultureInfo.InvariantCulture, $"{ItemsPath}/{mediaItemId}/{HlsSegment}/{HlsPlaylistFileName}?{SignatureQueryName}={Uri.EscapeDataString(signature)}");
	}

	/// <summary>
	/// HLS のプレイリストに書く、署名付きのセグメントの URI（プレイリストからの相対パス）を生成します。
	/// Cookie を送らないプレイヤーでも再生できるよう、セグメントにも署名を付けます。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <param name="signature">ファイルごとの署名</param>
	/// <returns>相対パスとクエリ文字列</returns>
	public static string CreateSignedHlsSegmentUri(int segmentIndex, string signature) {
		return string.Create(CultureInfo.InvariantCulture, $"{segmentIndex}{HlsSegmentExtension}?{SignatureQueryName}={Uri.EscapeDataString(signature)}");
	}
}