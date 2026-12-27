using System.Globalization;
using System.Text;
using System.Text.Json;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Utils;
using MediaDeck.WebViewer.Media;
using MediaDeck.WebViewer.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// Web サーバーの画面と API のエンドポイント
/// </summary>
internal static class WebViewerEndpoints {
	/// <summary>
	/// 1 回の一覧取得の既定の件数
	/// </summary>
	private const int DefaultTake = 60;

	/// <summary>
	/// PIN ログイン API の要求本文の上限（バイト）
	/// </summary>
	private const int MaxLoginRequestBytes = 1024;

	/// <summary>
	/// 再生位置を記録する API の要求本文の上限（バイト）
	/// </summary>
	private const int MaxPlaybackRequestBytes = 1024;

	/// <summary>
	/// 受け付ける動画の長さの上限（秒）。これより大きい値は <see cref="TimeSpan"/> への変換で失敗することがあるため受け付けない
	/// </summary>
	private const double MaxPlaybackSeconds = 1_000_000;

	/// <summary>
	/// サムネイルとページの画像をブラウザにキャッシュさせる時間
	/// </summary>
	private const string ImageCacheControl = "private, max-age=600";

	/// <summary>
	/// 変換しながら再生する動画（HLS）のプレイリストとセグメントのキャッシュの指定。
	/// 元の動画が更新されると内容が変わるため、ブラウザにはキャッシュさせない
	/// </summary>
	private const string StreamCacheControl = "no-cache";

	/// <summary>
	/// ファイルのキャッシュの指定（ブラウザーに保存してよいが、使う前に変わっていないかを必ず確認させる）。
	/// 指定しないと、ブラウザーが更新日時の古さから有効期間を推測し、編集したファイルの古い内容を何日も表示することがある
	/// </summary>
	private const string FileCacheControl = "private, no-cache";

	/// <summary>
	/// API の JSON の書式（キャメルケース）
	/// </summary>
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	/// <summary>
	/// 画面の種別の名前とメディアの種別の対応
	/// </summary>
	private static readonly Dictionary<string, MediaType> MediaTypeNames = new(StringComparer.OrdinalIgnoreCase) {
		["image"] = MediaType.Image,
		["video"] = MediaType.Video,
		["pdf"] = MediaType.Pdf,
		["archive"] = MediaType.Archive,
	};

	/// <summary>
	/// エンドポイントを登録します。
	/// </summary>
	/// <param name="endpoints">登録先</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="assets">画面の HTML / JS / CSS</param>
	public static void Map(IEndpointRouteBuilder endpoints, WebViewerServerContext context, WebViewerStaticAssets assets) {
		var logger = context.LoggerFactory.CreateLogger(typeof(WebViewerEndpoints).FullName!);

		foreach (var path in WebViewerStaticAssets.RequestPaths) {
			endpoints.MapGet(path, (HttpContext http) => {
				if (!assets.TryGet(path, out var content, out var contentType)) {
					return Results.NotFound();
				}
				http.Response.Headers.CacheControl = "no-cache";
				if (path == WebViewerStaticAssets.IndexPath) {
					// 文言の取得に失敗しても画面に文言が出るよう、ブラウザーの言語の文言を HTML に埋め込む
					http.Response.Headers.Vary = "Accept-Language";
					var strings = context.Strings.Get(http.Request.Headers.AcceptLanguage.ToString());
					content = WebViewerStaticAssets.RenderIndex(content, strings, JsonSerializer.Serialize(strings, JsonOptions));
				}
				return Results.Bytes(content, contentType);
			});
		}

		endpoints.MapGet(WebViewerRoutes.StringsPath, (HttpContext http) => {
			http.Response.Headers.Vary = "Accept-Language";
			return Results.Json(context.Strings.Get(http.Request.Headers.AcceptLanguage.ToString()), JsonOptions);
		});

		endpoints.MapPost(WebViewerRoutes.LoginPath, (HttpContext http, CancellationToken cancellationToken) => LoginAsync(http, context.AccessControl, cancellationToken));

		// 認証はミドルウェアで済んでいるため、ここまで届いた場合はログイン済み
		endpoints.MapGet(WebViewerRoutes.SessionPath, () => Results.NoContent());

		endpoints.MapGet(WebViewerRoutes.ItemsPath, ([AsParameters] WebViewerItemsQuery query, CancellationToken cancellationToken) =>
			SearchItemsAsync(query, context, cancellationToken));

		endpoints.MapGet(WebViewerRoutes.SuggestPath, async (string? q, CancellationToken cancellationToken) => {
			var suggestions = await context.Suggestions.SuggestAsync(q, cancellationToken).ConfigureAwait(false);
			return Results.Json(suggestions.Select(ToDto).ToList(), JsonOptions);
		});

		endpoints.MapGet(WebViewerRoutes.TagsPath, () => Results.Json(context.Library.GetTags(), JsonOptions));

		endpoints.MapGet(WebViewerRoutes.FoldersPath, async (string? path, CancellationToken cancellationToken) =>
			Results.Json(await context.Suggestions.GetChildFoldersAsync(path, cancellationToken).ConfigureAwait(false), JsonOptions));

		endpoints.MapGet(WebViewerRoutes.AlbumsPath, async (CancellationToken cancellationToken) =>
			Results.Json(await context.Library.GetAlbumsAsync(cancellationToken).ConfigureAwait(false), JsonOptions));

		endpoints.MapGet(WebViewerRoutes.FiltersPath, () => Results.Json(context.Library.GetFilters(), JsonOptions));

		endpoints.MapGet(WebViewerRoutes.SortsPath, () =>
			Results.Json(context.SortCatalog.GetOptions().Select(x => new WebViewerSortDto(x.Id, x.Name)).ToList(), JsonOptions));

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/thumbnail", async (HttpContext http, long id, bool? large, CancellationToken cancellationToken) => {
			var record = await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
			var path = record == null ? null : GetThumbnailPath(record, large == true, context.FilePathService);
			if (path == null || !File.Exists(path)) {
				return Results.NotFound();
			}
			http.Response.Headers.CacheControl = ImageCacheControl;
			return Results.File(path, MediaContentTypes.GetContentType(path), lastModified: File.GetLastWriteTimeUtc(path));
		});

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/info", async (long id, CancellationToken cancellationToken) => {
			var info = await context.Repository.FindInfoAsync(id, cancellationToken).ConfigureAwait(false);
			return info == null ? Results.NotFound() : Results.Json(info, JsonOptions);
		});

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.PlaybackSegment}", async (long id, CancellationToken cancellationToken) => {
			var stored = await context.Repository.FindPlaybackAsync(id, cancellationToken).ConfigureAwait(false);
			if (stored == null) {
				return Results.NotFound();
			}
			var position = context.ResumePositions.GetResumePosition(id, stored.ResumeSeconds, stored.DurationSeconds);
			return Results.Json(new WebViewerPlaybackResponse(position?.TotalSeconds), JsonOptions);
		});

		endpoints.MapPost($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.PlaybackSegment}", (HttpContext http, long id, CancellationToken cancellationToken) =>
			ReportPlaybackAsync(http, id, context, cancellationToken));

		endpoints.MapPost($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.ViewSegment}", (HttpContext http, long id, CancellationToken cancellationToken) =>
			RecordViewAsync(http, id, context, cancellationToken));

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/image", async (HttpContext http, long id, CancellationToken cancellationToken) => {
			var record = await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
			if (record is not { MediaType: MediaType.Image } || !File.Exists(record.FilePath)) {
				return Results.NotFound();
			}
			if (MediaContentTypes.IsBrowserDisplayableImage(record.FilePath)) {
				return CreateFileResult(http, record.FilePath, MediaContentTypes.GetContentType(record.FilePath));
			}
			try {
				var convertedPath = await context.ImageConverter.GetConvertedImagePathAsync(record, cancellationToken).ConfigureAwait(false);
				return CreateFileResult(http, convertedPath, "image/jpeg");
			} catch (Exception ex) when (ex is not OperationCanceledException) {
				// 画面側では大きいサムネイルの表示に切り替えるため、ログに残して失敗を返す
				logger.LogWarning(ex, "Web ビューア向けの画像の変換に失敗しました。MediaItemId={MediaItemId}", id);
				return Results.StatusCode(StatusCodes.Status500InternalServerError);
			}
		});

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.PagesSegment}", (long id, CancellationToken cancellationToken) =>
			ReadPagesAsync(id, context, logger, async record =>
				Results.Json(new WebViewerPagesResponse(await context.PageReader.GetPageCountAsync(record, cancellationToken).ConfigureAwait(false)), JsonOptions), cancellationToken));

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.PagesSegment}/{{number:int}}", (HttpContext http, long id, int number, CancellationToken cancellationToken) =>
			ReadPagesAsync(id, context, logger, async record => {
				if (await context.PageReader.ReadPageAsync(record, number - 1, cancellationToken).ConfigureAwait(false) is not { } page) {
					return Results.NotFound();
				}
				http.Response.Headers.CacheControl = ImageCacheControl;
				return Results.Bytes(page.Content, page.ContentType);
			}, cancellationToken));

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.FileSegment}", async (HttpContext http, long id, bool? download, CancellationToken cancellationToken) => {
			var record = await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
			if (record == null || record.MediaType == MediaType.FolderGroup || !File.Exists(record.FilePath)) {
				return Results.NotFound();
			}
			var contentType = MediaContentTypes.GetContentType(record.FilePath);
			// 画像・動画・音声・PDF 以外（HTML や SVG など）は、Web ビューアの画面と同じオリジンで動かないようダウンロードとして返す
			var asAttachment = download == true || !MediaContentTypes.IsSafeInlineContentType(contentType);
			// シークと iOS Safari での動画再生には Range 要求への対応が必須
			return CreateFileResult(http, record.FilePath, contentType, asAttachment ? Path.GetFileName(record.FilePath) : null);
		});

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.HlsSegment}/{WebViewerRoutes.HlsPlaylistFileName}", (HttpContext http, long id, CancellationToken cancellationToken) =>
			GetHlsPlaylistAsync(http, id, context, cancellationToken));

		endpoints.MapGet($"{WebViewerRoutes.ItemsPath}/{{id:long}}/{WebViewerRoutes.HlsSegment}/{{fileName}}", (HttpContext http, long id, string fileName, CancellationToken cancellationToken) =>
			GetHlsSegmentAsync(http, id, fileName, context, logger, cancellationToken));
	}

	/// <summary>
	/// ファイルを、ブラウザーが内容の変化を確認できる形（更新日時と大きさから作る ETag と、更新日時を付けた形）で返します。
	/// </summary>
	/// <param name="http">HTTP コンテキスト</param>
	/// <param name="path">ファイルのパス</param>
	/// <param name="contentType">Content-Type</param>
	/// <param name="downloadName">ダウンロードとして返す場合のファイル名。画面に表示させる場合は <c>null</c></param>
	/// <returns>応答</returns>
	private static IResult CreateFileResult(HttpContext http, string path, string contentType, string? downloadName = null) {
		var file = new FileInfo(path);
		var entityTag = new EntityTagHeaderValue(string.Create(CultureInfo.InvariantCulture, $"\"{file.LastWriteTimeUtc.Ticks:x}-{file.Length:x}\""));
		http.Response.Headers.CacheControl = FileCacheControl;
		return Results.File(path, contentType, downloadName, file.LastWriteTimeUtc, entityTag, enableRangeProcessing: true);
	}

	/// <summary>
	/// 条件に一致するメディアアイテムの一覧を返します。
	/// </summary>
	/// <param name="query">一覧・検索 API のクエリ文字列</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答。メディアの種別が不正な場合は 400</returns>
	private static async Task<IResult> SearchItemsAsync(WebViewerItemsQuery query, WebViewerServerContext context, CancellationToken cancellationToken) {
		MediaType? mediaType = null;
		if (!string.IsNullOrEmpty(query.Type)) {
			if (!MediaTypeNames.TryGetValue(query.Type, out var parsed)) {
				return Results.BadRequest();
			}
			mediaType = parsed;
		}
		var request = new WebViewerSearchRequest(query.Q, mediaType, query.Skip ?? 0, query.Take ?? DefaultTake, query.MaxId) {
			TagIds = query.Tag ?? [],
			FolderPath = string.IsNullOrWhiteSpace(query.Folder) ? null : query.Folder,
			AlbumPath = string.IsNullOrWhiteSpace(query.Album) ? null : query.Album,
			MinRate = query.Rate ?? 0,
			FilterConditions = context.Library.CreateFilterConditions(query.Filter ?? []),
			// アプリ本体で削除されたソート条件が指定された場合は、既定の並び順にする
			Sort = query.Sort is { } sortId ? context.SortCatalog.FindKeys(sortId) : [],
			Reverse = query.Reverse == true,
			Seed = query.Seed ?? 1,
		};
		var result = await context.Repository.SearchAsync(request, cancellationToken).ConfigureAwait(false);
		var items = result.Items.Select(x => ToDto(x, context)).ToList();
		return Results.Json(new WebViewerItemsResponse(result.TotalCount, result.MaxMediaItemId, items), JsonOptions);
	}

	/// <summary>
	/// ページをめくって読むファイルを読み、応答を返します。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="logger">ロガー</param>
	/// <param name="read">ファイルを読んで応答を作る処理</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答。ファイルがない場合は 404、壊れているなどで読めない場合は 500</returns>
	private static async Task<IResult> ReadPagesAsync(long id, WebViewerServerContext context, ILogger logger, Func<WebViewerMediaRecord, Task<IResult>> read, CancellationToken cancellationToken) {
		var record = await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
		if (record == null || !File.Exists(record.FilePath)) {
			return Results.NotFound();
		}
		try {
			return await read(record).ConfigureAwait(false);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			// 画面側ではダウンロードの案内に切り替えるため、ログに残して失敗を返す
			logger.LogWarning(ex, "Web ビューア向けのページの読み込みに失敗しました。MediaItemId={MediaItemId}", id);
			return Results.StatusCode(StatusCodes.Status500InternalServerError);
		}
	}

	/// <summary>
	/// 動画の今の再生位置を記録します。
	/// </summary>
	/// <remarks>
	/// ほかのサイトのページから書き換えられないよう、JSON 以外の要求は受け付けません（JSON の要求は、別のオリジンからはブラウザが事前に確認して止めます）。
	/// </remarks>
	/// <param name="http">HTTP コンテキスト</param>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答。要求が不正な場合は 400、動画が見つからない場合は 404</returns>
	private static async Task<IResult> ReportPlaybackAsync(HttpContext http, long id, WebViewerServerContext context, CancellationToken cancellationToken) {
		if (http.Request.ContentLength is null or > MaxPlaybackRequestBytes) {
			return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
		}
		WebViewerPlaybackRequest? request;
		try {
			request = await http.Request.ReadFromJsonAsync<WebViewerPlaybackRequest>(JsonOptions, cancellationToken).ConfigureAwait(false);
		} catch (Exception ex) when (ex is JsonException or InvalidOperationException) {
			return Results.BadRequest();
		}
		if (request is not { Position: >= 0 and <= MaxPlaybackSeconds, Duration: > 0 and <= MaxPlaybackSeconds }) {
			return Results.BadRequest();
		}
		var stored = await context.Repository.FindPlaybackAsync(id, cancellationToken).ConfigureAwait(false);
		if (stored == null) {
			return Results.NotFound();
		}
		context.ResumePositions.Report(id, stored.ResumeSeconds, TimeSpan.FromSeconds(request.Position), TimeSpan.FromSeconds(request.Duration), request.IsSuspended);
		return Results.NoContent();
	}

	/// <summary>
	/// ファイルを開いたことを履歴に記録します。
	/// </summary>
	/// <remarks>
	/// 画面は前後の画像を先に読み込むため、画像の要求ではなく、画面からの知らせで記録します。
	/// ほかのサイトのページから記録されないよう、再生位置の記録と同じく JSON 以外の要求は受け付けません。
	/// </remarks>
	/// <param name="http">HTTP コンテキスト</param>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答。要求が不正な場合は 400、ファイルが見つからない場合は 404</returns>
	private static async Task<IResult> RecordViewAsync(HttpContext http, long id, WebViewerServerContext context, CancellationToken cancellationToken) {
		if (!http.Request.HasJsonContentType()) {
			return Results.BadRequest();
		}
		if (await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false) == null) {
			return Results.NotFound();
		}
		context.ViewHistory.Record(id, MediaViewSource.WebViewer);
		return Results.NoContent();
	}

	/// <summary>
	/// 変換しながら再生する動画の HLS のプレイリストを返します。
	/// </summary>
	/// <param name="http">HTTP コンテキスト</param>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答。変換できる環境でない場合は 503、動画を解析できない場合は 404</returns>
	private static async Task<IResult> GetHlsPlaylistAsync(HttpContext http, long id, WebViewerServerContext context, CancellationToken cancellationToken) {
		var record = await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
		if (record is not { MediaType: MediaType.Video } || !File.Exists(record.FilePath)) {
			return Results.NotFound();
		}
		// 画面側では再生できなかった場合にダウンロードの案内へ切り替えるため、変換できない理由は状態コードだけで返す
		if (await context.VideoTranscoder.GetEncoderAsync(cancellationToken).ConfigureAwait(false) == null) {
			return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
		}
		var mediaInfo = await context.VideoTranscoder.GetMediaInfoAsync(record, cancellationToken).ConfigureAwait(false);
		if (mediaInfo == null) {
			return Results.NotFound();
		}
		var signature = context.AccessControl.CreateItemSignature(id);
		var playlist = HlsPlaylist.Create(mediaInfo.DurationSeconds, segment => WebViewerRoutes.CreateSignedHlsSegmentUri(segment, signature));
		http.Response.Headers.CacheControl = StreamCacheControl;
		return Results.Text(playlist, HlsPlaylist.PlaylistContentType, Encoding.UTF8);
	}

	/// <summary>
	/// 変換しながら再生する動画の HLS のセグメントを返します。まだ変換していない場合は、変換が終わるまで待ちます。
	/// </summary>
	/// <param name="http">HTTP コンテキスト</param>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="fileName">セグメントのファイル名（{n}.ts）</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="logger">ロガー</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答</returns>
	private static async Task<IResult> GetHlsSegmentAsync(HttpContext http, long id, string fileName, WebViewerServerContext context, ILogger logger, CancellationToken cancellationToken) {
		if (!WebViewerRoutes.TryParseHlsSegmentFileName(fileName, out var segmentIndex)) {
			return Results.NotFound();
		}
		var record = await context.Repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
		if (record is not { MediaType: MediaType.Video } || !File.Exists(record.FilePath)) {
			return Results.NotFound();
		}
		string? path;
		try {
			path = await context.VideoTranscoder.GetSegmentPathAsync(record, segmentIndex, cancellationToken).ConfigureAwait(false);
		} catch (TimeoutException ex) {
			logger.LogWarning(ex, "Web ビューア向けの動画の変換が時間内に終わりませんでした。MediaItemId={MediaItemId}, Segment={Segment}", id, segmentIndex);
			return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			logger.LogWarning(ex, "Web ビューア向けの動画の変換に失敗しました。MediaItemId={MediaItemId}, Segment={Segment}", id, segmentIndex);
			return Results.StatusCode(StatusCodes.Status500InternalServerError);
		}
		if (path == null) {
			return Results.NotFound();
		}
		http.Response.Headers.CacheControl = StreamCacheControl;
		return Results.File(path, HlsPlaylist.SegmentContentType, enableRangeProcessing: true);
	}

	/// <summary>
	/// PIN を照合し、一致した場合はセッション Cookie を設定します。
	/// </summary>
	/// <param name="http">HTTP コンテキスト</param>
	/// <param name="accessControl">アクセス制御</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>応答</returns>
	private static async Task<IResult> LoginAsync(HttpContext http, WebViewerAccessControl accessControl, CancellationToken cancellationToken) {
		if (http.Request.ContentLength is > MaxLoginRequestBytes) {
			return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
		}
		WebViewerLoginRequest? request;
		try {
			request = await http.Request.ReadFromJsonAsync<WebViewerLoginRequest>(JsonOptions, cancellationToken).ConfigureAwait(false);
		} catch (Exception ex) when (ex is JsonException or InvalidOperationException) {
			// JSON でない要求は PIN の不一致と区別せず、照合の回数にも数えない
			return Results.BadRequest();
		}

		var result = accessControl.VerifyPin(request?.Pin);
		switch (result.Status) {
			case PinVerificationStatus.Success:
				WebViewerAccessMiddleware.AppendSessionCookie(http.Response, result.SessionId!);
				return Results.NoContent();
			case PinVerificationStatus.LockedOut:
				var retryAfterSeconds = (int)Math.Ceiling(result.RetryAfter!.Value.TotalSeconds);
				http.Response.Headers[HeaderNames.RetryAfter] = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
				return Results.Json(new WebViewerErrorResponse("locked", retryAfterSeconds), JsonOptions, statusCode: StatusCodes.Status429TooManyRequests);
			default:
				return Results.Json(new WebViewerErrorResponse("invalid"), JsonOptions, statusCode: StatusCodes.Status401Unauthorized);
		}
	}

	/// <summary>
	/// 検索欄の候補を API の項目に変換します。
	/// </summary>
	/// <param name="suggestion">候補</param>
	/// <returns>API の項目</returns>
	internal static WebViewerSuggestionDto ToDto(WebViewerSuggestion suggestion) {
		var kind = suggestion.Kind switch {
			WebViewerSuggestionKind.Tag => "tag",
			_ => "folder",
		};
		return new WebViewerSuggestionDto(kind, suggestion.Value, suggestion.Label, suggestion.Detail, suggestion.Count);
	}

	/// <summary>
	/// 一覧・検索 API の項目に変換します。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <returns>API の項目</returns>
	internal static WebViewerItemDto ToDto(WebViewerMediaRecord record, WebViewerServerContext context) {
		var signature = context.AccessControl.CreateItemSignature(record.Id);
		return new WebViewerItemDto(
			record.Id,
			Path.GetFileName(record.FilePath),
			ToMediaTypeName(record.MediaType),
			ToOpenModeName(MediaContentTypes.GetOpenMode(record.MediaType, record.FilePath)),
			record.Width,
			record.Height,
			record.FileSize,
			record.Duration,
			record.ThumbnailFileName != null,
			record.ThumbnailFileName != null && record.LargeThumbnailSize != null,
			ThumbnailFileName.IsTransparent(record.ThumbnailFileName),
			WebViewerRoutes.CreateSignedFilePath(record.Id, signature),
			record.MediaType == MediaType.Video ? WebViewerRoutes.CreateSignedHlsPlaylistPath(record.Id, signature) : null);
	}

	/// <summary>
	/// サムネイルのパスを取得します。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <param name="large">大きいサムネイルを優先するかどうか（ない場合は小さいサムネイル）</param>
	/// <param name="filePathService">パスの解決に使うサービス</param>
	/// <returns>サムネイルのパス。未作成の場合は <c>null</c></returns>
	private static string? GetThumbnailPath(WebViewerMediaRecord record, bool large, IFilePathService filePathService) {
		if (record.ThumbnailFileName is not { } thumbnailFileName) {
			return null;
		}
		if (large && record.LargeThumbnailSize is { } largeSize) {
			var largePath = filePathService.GetLargeThumbnailAbsoluteFilePath(thumbnailFileName, largeSize);
			if (File.Exists(largePath)) {
				return largePath;
			}
		}
		return filePathService.GetThumbnailAbsoluteFilePath(thumbnailFileName, record.ThumbnailSize);
	}

	/// <summary>
	/// メディアの種別を画面で使う名前に変換します。
	/// </summary>
	/// <param name="mediaType">メディアの種別</param>
	/// <returns>名前</returns>
	private static string ToMediaTypeName(MediaType mediaType) {
		return mediaType switch {
			MediaType.Image => "image",
			MediaType.Video => "video",
			MediaType.Pdf => "pdf",
			MediaType.Archive => "archive",
			_ => "unknown"
		};
	}

	/// <summary>
	/// 開き方を画面で使う名前に変換します。
	/// </summary>
	/// <param name="openMode">開き方</param>
	/// <returns>名前</returns>
	private static string ToOpenModeName(WebViewerOpenMode openMode) {
		return openMode switch {
			WebViewerOpenMode.Image => "image",
			WebViewerOpenMode.Video => "video",
			WebViewerOpenMode.Stream => "stream",
			WebViewerOpenMode.Pages => "pages",
			_ => "file"
		};
	}
}