using MediaDeck.WebViewer.Network;
using MediaDeck.WebViewer.Security;
using MediaDeck.WebViewer.Services;
using Microsoft.AspNetCore.Http;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// Web サーバーへのすべての要求に対し、接続元の制限・セキュリティ関連のヘッダー付与・認証を行うミドルウェア
/// </summary>
internal static class WebViewerAccessMiddleware {
	/// <summary>
	/// 画面と API の Content-Security-Policy。自分自身以外からのスクリプト・画像等の読み込みを禁止する
	/// </summary>
	private const string ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; media-src 'self'; style-src 'self'; script-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";

	/// <summary>
	/// 要求を処理します。
	/// </summary>
	/// <param name="context">HTTP コンテキスト</param>
	/// <param name="next">次の処理</param>
	/// <param name="accessControl">アクセス制御</param>
	/// <param name="activityMonitor">閲覧している間、PC をスリープさせないための監視</param>
	/// <param name="deviceTracker">閲覧した端末の記録</param>
	/// <returns>処理を表すタスク</returns>
	public static async Task InvokeAsync(HttpContext context, RequestDelegate next, WebViewerAccessControl accessControl, WebViewerActivityMonitor activityMonitor, WebViewerDeviceTracker deviceTracker) {
		// ルーターのポート開放などでインターネット側から届いた接続は、認証の前に拒否する
		if (!LocalNetworkAddresses.IsLocalNetworkAddress(context.Connection.RemoteIpAddress, context.Connection.LocalIpAddress)) {
			context.Response.StatusCode = StatusCodes.Status403Forbidden;
			return;
		}

		// DNS rebinding を防ぐため、この PC を指す名前・IP アドレス以外の Host で届いた要求は、PIN の設定にかかわらず拒否する
		if (!accessControl.IsAllowedHost(context.Request.Host.Host)) {
			context.Response.StatusCode = StatusCodes.Status400BadRequest;
			return;
		}

		ApplySecurityHeaders(context.Response);

		var request = context.Request;
		var cookieSessionId = request.Cookies[WebViewerAccessControl.SessionCookieName];
		// QR コードの URL で開かれた場合は、トークンを照合してセッションを発行し、トークンを含まない URL へ移動させる
		if (request.Path == "/" && request.Query.TryGetValue(WebViewerRoutes.TokenQueryName, out var token)) {
			// ログイン済みの端末が QR コードを読み直した場合は、同じ端末が一覧に重ならないよう今のセッションを使い続ける
			if (accessControl.IsValidSession(cookieSessionId)) {
				context.Response.Redirect("/");
				return;
			}
			if (accessControl.TryCreateSessionWithToken(token.ToString(), out var sessionId)) {
				AppendSessionCookie(context.Response, sessionId!);
				context.Response.Redirect("/");
				return;
			}
		}

		// 画面の表示とログインに必要なものは、まだ閲覧ではないため記録しない
		if (WebViewerRoutes.IsPublicPath(request.Path)) {
			if (request.Path == "/" && accessControl.IsValidSession(cookieSessionId)) {
				// 使い続けている間は、Cookie の期限も画面を開くたびに延ばす
				AppendSessionCookie(context.Response, cookieSessionId!);
			}
			await next(context).ConfigureAwait(false);
			return;
		}

		// PIN を必須にしない設定の場合は、LAN 内からの要求をすべて通す
		var deviceName = WebViewerDeviceTracker.CreateDeviceName(request.Headers.UserAgent.ToString());
		var sessionKey = accessControl.UseSession(cookieSessionId, deviceName);
		var isDeviceAllowed = sessionKey != null || !accessControl.IsPinRequired;
		if (isDeviceAllowed || IsSignedItemRequest(request, accessControl)) {
			if (isDeviceAllowed) {
				// 署名だけで受け付けた要求は、どの端末の外部プレイヤーか分からないため記録しない
				deviceTracker.Record(sessionKey, context.Connection.RemoteIpAddress, deviceName);
			}
			activityMonitor.BeginRequest();
			try {
				await next(context).ConfigureAwait(false);
			} finally {
				activityMonitor.EndRequest();
			}
			return;
		}

		context.Response.StatusCode = StatusCodes.Status401Unauthorized;
	}

	/// <summary>
	/// セッション ID を保持する Cookie を設定します。
	/// </summary>
	/// <param name="response">HTTP レスポンス</param>
	/// <param name="sessionId">セッション ID</param>
	public static void AppendSessionCookie(HttpResponse response, string sessionId) {
#pragma warning disable S2092 // 平文 HTTP で待ち受ける設定では Secure の Cookie をブラウザが保存しないため、HTTPS で受けた場合だけ付ける
		response.Cookies.Append(WebViewerAccessControl.SessionCookieName, sessionId, new CookieOptions {
			HttpOnly = true,
			// QR コードの読み取りアプリなど外部から開かれた直後のリダイレクトでも Cookie が送られるよう Lax にする
			SameSite = SameSiteMode.Lax,
			Secure = response.HttpContext.Request.IsHttps,
			Path = "/",
			IsEssential = true,
			MaxAge = WebViewerAccessControl.SessionLifetime
		});
#pragma warning restore S2092
	}

	/// <summary>
	/// 外部プレイヤー向けのファイル、または変換しながら再生する動画（HLS）の、署名付きの要求かどうかを判定します。
	/// </summary>
	/// <param name="request">HTTP リクエスト</param>
	/// <param name="accessControl">アクセス制御</param>
	/// <returns>署名が正しい要求であれば true</returns>
	private static bool IsSignedItemRequest(HttpRequest request, WebViewerAccessControl accessControl) {
		return (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
			&& WebViewerRoutes.TryParseSignedItemPath(request.Path, out var mediaItemId)
			&& accessControl.IsValidItemSignature(mediaItemId, request.Query[WebViewerRoutes.SignatureQueryName].ToString());
	}

	/// <summary>
	/// セキュリティ関連のヘッダーを付与します。
	/// </summary>
	/// <param name="response">HTTP レスポンス</param>
	private static void ApplySecurityHeaders(HttpResponse response) {
		var headers = response.Headers;
		headers.XContentTypeOptions = "nosniff";
		headers.XFrameOptions = "DENY";
		headers["Referrer-Policy"] = "no-referrer";
		headers.ContentSecurityPolicy = ContentSecurityPolicy;
	}
}