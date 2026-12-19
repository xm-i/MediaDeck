namespace MediaDeck.WebViewer.Server;

/// <summary>
/// 一覧・検索 API の応答
/// </summary>
/// <param name="TotalCount">条件に一致する件数</param>
/// <param name="MaxId">次のページの取得で指定するメディアアイテム ID の上限</param>
/// <param name="Items">このページの項目</param>
internal sealed record WebViewerItemsResponse(int TotalCount, long? MaxId, IReadOnlyList<WebViewerItemDto> Items);

/// <summary>
/// 一覧・検索 API の項目
/// </summary>
/// <param name="Id">メディアアイテム ID</param>
/// <param name="Name">ファイル名（フォルダーのパスは含めない）</param>
/// <param name="MediaType">メディアの種別（image / video / pdf / archive / unknown）</param>
/// <param name="OpenMode">画面での開き方（image / video / stream / file）</param>
/// <param name="Width">幅（px）</param>
/// <param name="Height">高さ（px）</param>
/// <param name="FileSize">ファイルサイズ（バイト）</param>
/// <param name="Duration">動画の長さ（秒）。動画以外は <c>null</c></param>
/// <param name="HasThumbnail">サムネイルがあるかどうか</param>
/// <param name="HasLargeThumbnail">大きいサムネイルがあるかどうか</param>
/// <param name="ExternalUrl">外部プレイヤーへ渡す、署名付きのファイルのパス</param>
/// <param name="StreamUrl">変換しながら再生するための、署名付きの HLS のプレイリストのパス。動画以外は <c>null</c></param>
internal sealed record WebViewerItemDto(
	long Id,
	string Name,
	string MediaType,
	string OpenMode,
	int Width,
	int Height,
	long FileSize,
	double? Duration,
	bool HasThumbnail,
	bool HasLargeThumbnail,
	string ExternalUrl,
	string? StreamUrl);

/// <summary>
/// PIN ログイン API の要求
/// </summary>
/// <param name="Pin">PIN</param>
internal sealed record WebViewerLoginRequest(string? Pin);

/// <summary>
/// API のエラー応答
/// </summary>
/// <param name="Error">エラーの種別（invalid / locked 等）</param>
/// <param name="RetryAfterSeconds">再試行できるまでの秒数。該当しない場合は <c>null</c></param>
internal sealed record WebViewerErrorResponse(string Error, int? RetryAfterSeconds = null);