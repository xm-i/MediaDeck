using MediaDeck.Composition.Enum;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// Web ビューアの一覧・検索の条件
/// </summary>
/// <param name="Keyword">キーワード（空白区切りで AND 検索）。指定しない場合は <c>null</c></param>
/// <param name="MediaType">絞り込むメディアの種別。指定しない場合は <c>null</c></param>
/// <param name="Skip">読み飛ばす件数</param>
/// <param name="Take">取得する件数</param>
/// <param name="MaxMediaItemId">
/// 対象とするメディアアイテム ID の上限。追加読み込みの間に登録されたファイルで並びがずれないよう、1 ページ目で返した値を以降のページで指定する。
/// 1 ページ目は <c>null</c>
/// </param>
internal sealed record WebViewerSearchRequest(string? Keyword, MediaType? MediaType, int Skip, int Take, long? MaxMediaItemId);

/// <summary>
/// Web ビューアの一覧・検索の結果
/// </summary>
/// <param name="TotalCount">条件に一致する件数</param>
/// <param name="MaxMediaItemId">対象としたメディアアイテム ID の上限。次のページの取得で指定する</param>
/// <param name="Items">このページの項目</param>
internal sealed record WebViewerSearchResult(int TotalCount, long? MaxMediaItemId, IReadOnlyList<WebViewerMediaRecord> Items);

/// <summary>
/// Web ビューアで扱うメディアアイテムの情報
/// </summary>
/// <param name="Id">メディアアイテム ID</param>
/// <param name="MediaType">メディアの種別</param>
/// <param name="FilePath">ファイルのパス</param>
/// <param name="Width">幅（px）</param>
/// <param name="Height">高さ（px）</param>
/// <param name="FileSize">ファイルサイズ（バイト）</param>
/// <param name="Duration">動画の長さ（秒）。動画以外は <c>null</c></param>
/// <param name="ModifiedTime">ファイルの更新日時</param>
/// <param name="ThumbnailFileName">サムネイルの相対パス。未作成の場合は <c>null</c></param>
/// <param name="ThumbnailSize">サムネイルを作成したサイズ</param>
/// <param name="LargeThumbnailSize">大きいサムネイルを作成したサイズ。未作成の場合は <c>null</c></param>
internal sealed record WebViewerMediaRecord(
	long Id,
	MediaType MediaType,
	string FilePath,
	int Width,
	int Height,
	long FileSize,
	double? Duration,
	DateTime ModifiedTime,
	string? ThumbnailFileName,
	int ThumbnailSize,
	int? LargeThumbnailSize);