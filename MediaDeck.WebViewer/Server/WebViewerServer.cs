using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// アプリのプロセス内で動かす、LAN 内 Web ビューアの HTTP サーバー（Kestrel）
/// </summary>
internal sealed class WebViewerServer : IAsyncDisposable {
	/// <summary>
	/// 停止時に処理中の要求の完了を待つ時間の上限。動画の配信などは待たずに打ち切る
	/// </summary>
	private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(2);

	/// <summary>
	/// 受け付ける要求ヘッダーの合計サイズの上限（バイト）
	/// </summary>
	private const int MaxRequestHeadersTotalSize = 16 * 1024;

	/// <summary>
	/// 受け付ける要求本文の上限（バイト）。ログイン以外に本文を受け取る API はない
	/// </summary>
	private const long MaxRequestBodySize = 16 * 1024;

	private readonly WebApplication _app;
	private int _isDisposed;

	/// <summary>
	/// <see cref="WebViewerServer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="app">開始済みの Web アプリケーション</param>
	private WebViewerServer(WebApplication app) {
		this._app = app;
	}

	/// <summary>
	/// 待ち受けているポート番号
	/// </summary>
	public int Port {
		get {
			return new Uri(this._app.Urls.First()).Port;
		}
	}

	/// <summary>
	/// すべてのネットワークアダプターの指定したポートで待ち受けるサーバーを開始します。
	/// </summary>
	/// <param name="port">待ち受けポート番号。0 の場合は、空いているポートを OS が選ぶ（<see cref="Port"/> で取得できる）</param>
	/// <param name="certificate">HTTPS で使う秘密鍵付きの証明書。HTTP で待ち受ける場合は <c>null</c></param>
	/// <param name="context">エンドポイントが使うサービス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>開始したサーバー</returns>
	/// <exception cref="IOException">ポートが他のアプリに使われているなどで待ち受けを開始できなかった場合</exception>
	public static async Task<WebViewerServer> StartAsync(int port, X509Certificate2? certificate, WebViewerServerContext context, CancellationToken cancellationToken) {
		var assets = new WebViewerStaticAssets();
		var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions {
			// パッケージ版では作業フォルダーが書き込めない場所になることがあるため、実行ファイルのフォルダーを明示する
			ContentRootPath = AppContext.BaseDirectory,
			EnvironmentName = Environments.Production
		});

		builder.Logging.ClearProviders();
		// 要求ごとの情報ログでアプリのログが埋もれないよう、警告以上だけをアプリのログに残す
		builder.Logging.SetMinimumLevel(LogLevel.Warning);
		builder.Logging.AddProvider(new ForwardingLoggerProvider(context.LoggerFactory));

		builder.Services.AddSingleton<IHostLifetime, NoopHostLifetime>();
		builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = ShutdownTimeout);

		builder.WebHost.ConfigureKestrel(options => {
			options.AddServerHeader = false;
			options.Limits.MaxRequestHeadersTotalSize = MaxRequestHeadersTotalSize;
			options.Limits.MaxRequestBodySize = MaxRequestBodySize;
			options.ListenAnyIP(port, listen => {
				if (certificate != null) {
					listen.UseHttps(certificate);
				}
			});
		});

		var app = builder.Build();
		app.Use((http, next) => WebViewerAccessMiddleware.InvokeAsync(http, next, context.AccessControl, context.ActivityMonitor, context.DeviceTracker));
		WebViewerEndpoints.Map(app, context, assets);

		try {
			await app.StartAsync(cancellationToken).ConfigureAwait(false);
		} catch {
			await app.DisposeAsync().ConfigureAwait(false);
			throw;
		}
		return new WebViewerServer(app);
	}

	/// <summary>
	/// サーバーを停止して破棄します。何度呼び出しても 1 回だけ停止します。
	/// </summary>
	/// <returns>停止処理を表すタスク</returns>
	public async ValueTask DisposeAsync() {
		if (Interlocked.Exchange(ref this._isDisposed, 1) != 0) {
			return;
		}
		using var timeout = new CancellationTokenSource(ShutdownTimeout);
		try {
			await this._app.StopAsync(timeout.Token).ConfigureAwait(false);
		} finally {
			await this._app.DisposeAsync().ConfigureAwait(false);
		}
	}
}