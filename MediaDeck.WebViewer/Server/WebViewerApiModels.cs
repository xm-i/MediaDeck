namespace MediaDeck.WebViewer.Server;

/// <summary>
/// 一覧・検索 API のクエリ文字列
/// </summary>
/// <param name="Q">キーワード（空白区切りで AND 検索）</param>
/// <param name="Type">メディアの種別（image / video / pdf / archive）</param>
/// <param name="Tag">絞り込むタグの ID（複数指定で AND）</param>
/// <param name="Folder">絞り込むフォルダーのパス（サブフォルダーを含める）</param>
/// <param name="Album">絞り込むアルバムのパス（サブアルバムを含める）</param>
/// <param name="Rate">評価の下限（1～5）</param>
/// <param name="Filter">アプリ本体で保存したフィルターの ID（複数指定で AND）</param>
/// <param name="Sort">並べ替えに使うソート条件の ID。指定しない場合は登録日時の新しい順</param>
/// <param name="Reverse">並べ替えを逆順にするかどうか</param>
/// <param name="Seed">ランダムの並べ替えに使うシード値</param>
/// <param name="Skip">読み飛ばす件数</param>
/// <param name="Take">取得する件数</param>
/// <param name="MaxId">対象とするメディアアイテム ID の上限（2 ページ目以降で指定する）</param>
internal sealed record WebViewerItemsQuery(
	string? Q,
	string? Type,
	int[]? Tag,
	string? Folder,
	string? Album,
	int? Rate,
	Guid[]? Filter,
	Guid? Sort,
	bool? Reverse,
	int? Seed,
	int? Skip,
	int? Take,
	long? MaxId);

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
/// <param name="OpenMode">画面での開き方（image / video / stream / pages / file）</param>
/// <param name="Width">幅（px）</param>
/// <param name="Height">高さ（px）</param>
/// <param name="FileSize">ファイルサイズ（バイト）</param>
/// <param name="Duration">動画の長さ（秒）。動画以外は <c>null</c></param>
/// <param name="HasThumbnail">サムネイルがあるかどうか</param>
/// <param name="HasLargeThumbnail">大きいサムネイルがあるかどうか</param>
/// <param name="IsTransparent">画像に透明な部分があり、下に市松模様を敷くかどうか</param>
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
	bool IsTransparent,
	string ExternalUrl,
	string? StreamUrl);

/// <summary>
/// 検索欄の候補 API の項目
/// </summary>
/// <param name="Kind">候補の種別（tag / folder）</param>
/// <param name="Value">絞り込みに使う値（タグ ID またはフォルダーのパス）</param>
/// <param name="Label">表示名（タグ名またはフォルダー名）</param>
/// <param name="Detail">補足（一致した別名またはフォルダーのパス）。ない場合は <c>null</c></param>
/// <param name="Count">対象のファイル数</param>
internal sealed record WebViewerSuggestionDto(string Kind, string Value, string Label, string? Detail, int Count);

/// <summary>
/// 並べ替えの条件 API の項目
/// </summary>
/// <param name="Id">ソート条件の ID</param>
/// <param name="Name">表示名</param>
internal sealed record WebViewerSortDto(Guid Id, string Name);

/// <summary>
/// 続きから再生する位置の API の応答
/// </summary>
/// <param name="Position">続きから再生する位置（秒）。最初から再生する場合は <c>null</c></param>
internal sealed record WebViewerPlaybackResponse(double? Position);

/// <summary>
/// ページ数の API の応答
/// </summary>
/// <param name="Count">ページ数。読めるページがない場合は 0</param>
internal sealed record WebViewerPagesResponse(int Count);

/// <summary>
/// 再生位置を記録する API の要求
/// </summary>
/// <param name="Position">今の再生位置（秒）</param>
/// <param name="Duration">動画の長さ（秒）</param>
/// <param name="IsSuspended">一時停止や別の項目への切り替えなど、再生の区切りかどうか</param>
internal sealed record WebViewerPlaybackRequest(double Position, double Duration, bool IsSuspended);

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