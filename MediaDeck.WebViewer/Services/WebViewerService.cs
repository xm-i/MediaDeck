using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Stores.Config;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.WebViewer.Localization;
using MediaDeck.WebViewer.Media;
using MediaDeck.WebViewer.Network;
using MediaDeck.WebViewer.Qr;
using MediaDeck.WebViewer.Security;
using MediaDeck.WebViewer.Server;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Services;

/// <summary>
/// LAN 内 Web ビューアのサーバーを開始・停止し、設定の変更を反映するサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IWebViewerService))]
internal sealed class WebViewerService : ServiceBase, IWebViewerService {
	private readonly WebViewerConfigModel _config;
	private readonly IConfigStore _configStore;
	private readonly WebViewerMediaRepository _repository;
	private readonly WebViewerSuggestionRepository _suggestions;
	private readonly WebViewerLibraryRepository _library;
	private readonly WebViewerSortCatalog _sortCatalog;
	private readonly BrowserImageConverter _imageConverter;
	private readonly ArchivePageReader _archivePageReader;
	private readonly IPdfDocumentOperator _pdfDocumentOperator;
	private readonly WebViewerPageReader _pageReader;
	private readonly HlsTranscoder _videoTranscoder;
	private readonly WebViewerCertificateStore _certificateStore;
	private readonly IVideoResumePositionService _resumePositions;
	private readonly IMediaViewHistoryService _viewHistory;
	private readonly IFilePathService _filePathService;
	private readonly IStringProvider _stringProvider;
	private readonly ILoggerFactory _loggerFactory;
	private readonly ILogger<WebViewerService> _logger;
	private readonly WebViewerAccessControl _accessControl;
	private readonly WebViewerActivityMonitor _activityMonitor;
	private readonly WebViewerDeviceTracker _deviceTracker;

	/// <summary>
	/// ドメイン名の名前解決を待つ時間の上限
	/// </summary>
	internal static readonly TimeSpan HostNameResolveTimeout = TimeSpan.FromSeconds(3);

	/// <summary>
	/// サーバーの開始・停止を直列にするためのロック
	/// </summary>
	private readonly SemaphoreSlim _lifecycleLock;

	/// <summary>
	/// 接続情報の更新を直列にするためのロック
	/// </summary>
	private readonly Lock _accessInfoLock = new();

	private readonly ReactiveProperty<WebViewerServerState> _state;
	private readonly ReactiveProperty<WebViewerAccessInfo?> _accessInfo;
	private readonly ReactiveProperty<string?> _errorMessage;
	private readonly ReactiveProperty<WebViewerCertificateInfo?> _certificate;

	private WebViewerServer? _server;

	/// <summary>
	/// 稼働中のサーバーが HTTPS で使っている証明書。サーバーを停止してから破棄する
	/// </summary>
	private X509Certificate2? _serverCertificate;

	/// <summary>
	/// 稼働中のサーバーが HTTPS で使っている証明書の情報。HTTP の場合は <c>null</c>
	/// </summary>
	private WebViewerCertificateInfo? _serverCertificateInfo;
	private int _runningPort;

	/// <summary>
	/// 利用者がサーバーの開始を求めているかどうか。開始に失敗した後に設定が変わった場合も、開始し直すかどうかの判断に使う
	/// </summary>
	private volatile bool _isRunRequested;
	private int _isSubscribed;
	private int _isInitialized;

	/// <summary>
	/// <see cref="WebViewerService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">Web ビューア設定</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="repository">メディアアイテムのリポジトリ</param>
	/// <param name="suggestions">検索欄の候補とフォルダーの一覧のリポジトリ</param>
	/// <param name="library">絞り込みに使うタグ・アルバム・フィルターの一覧のリポジトリ</param>
	/// <param name="sortCatalog">画面で選べる並べ替えの条件</param>
	/// <param name="imageConverter">ブラウザ向けの画像変換</param>
	/// <param name="archivePageReader">アーカイブの中の画像の読み出し</param>
	/// <param name="pdfDocumentOperator">PDF のページを画像にする処理</param>
	/// <param name="videoTranscoder">ブラウザ向けの動画の変換（HLS）</param>
	/// <param name="certificateStore">HTTPS で使う証明書のストア</param>
	/// <param name="resumePositions">動画の続きから再生する位置（アプリ本体のプレイヤーと共有する）</param>
	/// <param name="viewHistory">ファイルを開いた履歴を記録するサービス（アプリ本体と共有する）</param>
	/// <param name="filePathService">サムネイルのパスの解決に使うサービス</param>
	/// <param name="appPathProvider">ログイン情報の保存先の取得に使うサービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="loggerFactory">ロガーファクトリー</param>
	public WebViewerService(
		WebViewerConfigModel config,
		IConfigStore configStore,
		WebViewerMediaRepository repository,
		WebViewerSuggestionRepository suggestions,
		WebViewerLibraryRepository library,
		WebViewerSortCatalog sortCatalog,
		BrowserImageConverter imageConverter,
		ArchivePageReader archivePageReader,
		IPdfDocumentOperator pdfDocumentOperator,
		HlsTranscoder videoTranscoder,
		WebViewerCertificateStore certificateStore,
		IVideoResumePositionService resumePositions,
		IMediaViewHistoryService viewHistory,
		IFilePathService filePathService,
		IAppPathProvider appPathProvider,
		IStringProvider stringProvider,
		ILoggerFactory loggerFactory) {
		this._config = config;
		this._configStore = configStore;
		this._repository = repository;
		this._suggestions = suggestions;
		this._library = library;
		this._sortCatalog = sortCatalog;
		this._imageConverter = imageConverter;
		this._archivePageReader = archivePageReader;
		this._pdfDocumentOperator = pdfDocumentOperator;
		this._pageReader = new WebViewerPageReader(this.CreatePageSource, TimeProvider.System).AddTo(this.CompositeDisposable);
		this._videoTranscoder = videoTranscoder;
		this._certificateStore = certificateStore;
		this._resumePositions = resumePositions;
		this._viewHistory = viewHistory;
		this._filePathService = filePathService;
		this._stringProvider = stringProvider;
		this._loggerFactory = loggerFactory;
		this._logger = loggerFactory.CreateLogger<WebViewerService>();
		this._activityMonitor = new WebViewerActivityMonitor(TimeProvider.System, static () => SystemSleepUtility.ResetIdleTimer()).AddTo(this.CompositeDisposable);
		this._accessControl = new WebViewerAccessControl(TimeProvider.System, new WebViewerSessionStore(appPathProvider.BaseDirectory, this._logger));
		this._deviceTracker = new WebViewerDeviceTracker(TimeProvider.System).AddTo(this.CompositeDisposable);
		this._deviceTracker.Restore(this._accessControl.GetSessions());
		this._lifecycleLock = new SemaphoreSlim(1, 1).AddTo(this.CompositeDisposable);
		this._state = new ReactiveProperty<WebViewerServerState>(WebViewerServerState.Stopped).AddTo(this.CompositeDisposable);
		this._accessInfo = new ReactiveProperty<WebViewerAccessInfo?>(null).AddTo(this.CompositeDisposable);
		this._errorMessage = new ReactiveProperty<string?>(null).AddTo(this.CompositeDisposable);
		this._certificate = new ReactiveProperty<WebViewerCertificateInfo?>(null).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<WebViewerServerState> State {
		get {
			return this._state;
		}
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<WebViewerAccessInfo?> AccessInfo {
		get {
			return this._accessInfo;
		}
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<string?> ErrorMessage {
		get {
			return this._errorMessage;
		}
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<WebViewerCertificateInfo?> Certificate {
		get {
			this.EnsureSubscribed();
			return this._certificate;
		}
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<IReadOnlyList<WebViewerDevice>> Devices {
		get {
			return this._deviceTracker.Devices;
		}
	}

	/// <inheritdoc />
	public void DisconnectDevice(Guid deviceId) {
		if (this._deviceTracker.Remove(deviceId) is { } sessionKey) {
			this._accessControl.RemoveSession(sessionKey);
			this._logger.LogInformation("Web ビューアの端末を切断しました。");
		}
	}

	/// <inheritdoc />
	public void Initialize() {
		if (Interlocked.Exchange(ref this._isInitialized, 1) != 0) {
			return;
		}
		this.EnsureSubscribed();
		if (this._config.StartOnLaunch.Value) {
			// 開始の失敗は状態に反映され、例外は送出されないため待たなくてよい
			_ = this.StartAsync();
		}
	}

	/// <inheritdoc />
	public async Task StartAsync() {
		this.EnsureSubscribed();
		this._isRunRequested = true;
		await this._lifecycleLock.WaitAsync().ConfigureAwait(false);
		try {
			if (this._server != null || !this._isRunRequested) {
				return;
			}
			await this.StartServerAsync().ConfigureAwait(false);
		} finally {
			this._lifecycleLock.Release();
		}
	}

	/// <inheritdoc />
	public async Task StopAsync() {
		this._isRunRequested = false;
		await this._lifecycleLock.WaitAsync().ConfigureAwait(false);
		try {
			await this.StopServerAsync().ConfigureAwait(false);
		} finally {
			this._lifecycleLock.Release();
		}
	}

	/// <inheritdoc />
	public void RegenerateCredentials() {
		this._accessControl.Regenerate();
		this._deviceTracker.Clear();
		this._logger.LogInformation("Web ビューアのアクセストークンと PIN を再発行しました。");
		this.RefreshAccessInfo();
	}

	/// <inheritdoc />
	public async Task<WebViewerCertificateInfo> GenerateCertificateAsync() {
		var hostName = NormalizeHostName(this._config.HostName.Value);
		var thumbprint = await Task.Run(() => {
			var dnsNames = WebViewerCertificates.CreateDnsNames(hostName, Environment.MachineName);
			var ipAddresses = WebViewerCertificates.CreateIpAddresses(hostName, LocalNetworkAddresses.GetLanIPv4Addresses());
			using var certificate = WebViewerCertificates.CreateSelfSigned(dnsNames, ipAddresses, DateTimeOffset.Now);
			return this.Install(certificate);
		}).ConfigureAwait(true);
		// 設定は画面にバインドされているため、呼び出し元（UI）のスレッドに戻ってから変更する
		var info = this.SelectCertificate(thumbprint);
		this._logger.LogInformation("Web ビューアの自己署名証明書を作成しました。Thumbprint={Thumbprint}", thumbprint);
		return info;
	}

	/// <inheritdoc />
	public async Task<WebViewerCertificateInfo> ImportCertificateAsync(string certificatePath, string? privateKeyPath, string? password) {
		var thumbprint = await Task.Run(() => {
			using var certificate = this.LoadCertificateFile(certificatePath, privateKeyPath, password);
			return this.Install(certificate);
		}).ConfigureAwait(true);
		// 設定は画面にバインドされているため、呼び出し元（UI）のスレッドに戻ってから変更する
		var info = this.SelectCertificate(thumbprint);
		this._logger.LogInformation("Web ビューアの証明書を読み込みました。Thumbprint={Thumbprint}", thumbprint);
		return info;
	}

	/// <inheritdoc />
	public bool RequiresPrivateKeyFile(string certificatePath) {
		return !WebViewerCertificates.IsPkcs12File(certificatePath) && !WebViewerCertificates.PemContainsPrivateKey(certificatePath);
	}

	/// <inheritdoc />
	public async Task<WebViewerHostNameCheckResult> CheckHostNameAsync(string hostName, CancellationToken cancellationToken) {
		try {
			return await CheckHostNameAsync(
				hostName,
				static (host, ct) => Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, ct),
				LocalNetworkAddresses.GetLanIPv4Addresses,
				HostNameResolveTimeout,
				cancellationToken).ConfigureAwait(false);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			// 確認は警告の表示のためだけなので、想定外の失敗も名前解決できなかったものとして扱う
			this._logger.LogWarning(ex, "Web ビューアのドメイン名を確認できませんでした。HostName={HostName}", hostName);
			return new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotResolved, []);
		}
	}

	/// <summary>
	/// ドメイン名を名前解決し、この PC の LAN 内の IP アドレスを指しているかどうかを確認します。
	/// </summary>
	/// <param name="hostName">ドメイン名（正しくない場合や空の場合は確認しない）</param>
	/// <param name="resolve">名前解決の処理</param>
	/// <param name="getLanAddresses">この PC の LAN 内の IP アドレスを取得する処理</param>
	/// <param name="timeout">名前解決を待つ時間の上限</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>確認の結果</returns>
	internal static async Task<WebViewerHostNameCheckResult> CheckHostNameAsync(
		string hostName,
		Func<string, CancellationToken, Task<IPAddress[]>> resolve,
		Func<IReadOnlyList<IPAddress>> getLanAddresses,
		TimeSpan timeout,
		CancellationToken cancellationToken) {
		var normalized = NormalizeHostName(hostName);
		if (normalized.Length == 0) {
			return new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotChecked, []);
		}

		var resolved = IPAddress.TryParse(normalized, out var literal)
			? [literal]
			: await ResolveAsync(normalized, resolve, timeout, cancellationToken).ConfigureAwait(false);
		var addresses = resolved
			.Where(x => x.AddressFamily == AddressFamily.InterNetwork)
			.Distinct()
			.ToList();
		if (addresses.Count == 0) {
			return new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotResolved, []);
		}

		var lanAddresses = getLanAddresses();
		var status = addresses.Any(lanAddresses.Contains) ? WebViewerHostNameCheckStatus.Matched : WebViewerHostNameCheckStatus.Mismatched;
		return new WebViewerHostNameCheckResult(status, addresses.Select(x => x.ToString()).ToList());
	}

	/// <summary>
	/// ドメイン名を名前解決します。解決できない場合や時間切れの場合は空を返します。
	/// </summary>
	/// <param name="hostName">ドメイン名</param>
	/// <param name="resolve">名前解決の処理</param>
	/// <param name="timeout">名前解決を待つ時間の上限</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>名前解決で得た IP アドレス</returns>
	private static async Task<IPAddress[]> ResolveAsync(
		string hostName,
		Func<string, CancellationToken, Task<IPAddress[]>> resolve,
		TimeSpan timeout,
		CancellationToken cancellationToken) {
		using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeoutSource.CancelAfter(timeout);
		try {
			// 名前解決がキャンセルに応じない環境でも、時間切れで待つのをやめる
			return await resolve(hostName, timeoutSource.Token).WaitAsync(timeoutSource.Token).ConfigureAwait(false);
		} catch (SocketException) {
			return [];
		} catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
			return [];
		}
	}

	/// <summary>
	/// 設定の変更とネットワークの変更の購読を開始します。2 回目以降の呼び出しは何もしません。
	/// </summary>
	private void EnsureSubscribed() {
		if (Interlocked.Exchange(ref this._isSubscribed, 1) != 0) {
			return;
		}

		this._config.IsPinRequired
			.Subscribe(x => {
				this._accessControl.IsPinRequired = x;
				this._deviceTracker.SetPinRequired(x);
				this.RefreshAccessInfo();
			})
			.AddTo(this.CompositeDisposable);

		this._config.KeepAwakeWhileViewing
			.Subscribe(x => this._activityMonitor.IsKeepAwakeEnabled = x)
			.AddTo(this.CompositeDisposable);

		this._config.HostName.AsUnitObservable()
			.Merge(this._config.QrCodeHost.AsUnitObservable())
			.Subscribe(_ => this.RefreshAccessInfo())
			.AddTo(this.CompositeDisposable);

		// 受け付ける Host の名前を、設定したドメイン名と PC 名に合わせる（DNS rebinding 対策）
		this._config.HostName
			.Subscribe(_ => this.UpdateAllowedHostNames())
			.AddTo(this.CompositeDisposable);

		this._config.CertificateThumbprint
			.Subscribe(this.LoadCertificateInfo)
			.AddTo(this.CompositeDisposable);

		// 稼働中（または開始に失敗した後）に待ち受けの設定が変わった場合は、最後の設定で開始し直す
		this._config.Port
			.CombineLatest(this._config.UseHttps, this._config.CertificateThumbprint, (port, useHttps, thumbprint) => (Port: port, UseHttps: useHttps, Thumbprint: thumbprint))
			.DistinctUntilChanged()
			.Skip(1)
			.SubscribeAwait(async (_, ct) => await this.RestartIfRequestedAsync(ct).ConfigureAwait(false), AwaitOperation.ThrottleFirstLast, false)
			.AddTo(this.CompositeDisposable);

		// IP アドレスが変わった場合（Wi-Fi の切り替えなど）は、QR コードの URL を作り直す
		NetworkChange.NetworkAddressChanged += this.OnNetworkAddressChanged;
		Disposable.Create(() => NetworkChange.NetworkAddressChanged -= this.OnNetworkAddressChanged).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 開始が求められていれば、現在の設定でサーバーを開始し直します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>処理を表すタスク</returns>
	private async Task RestartIfRequestedAsync(CancellationToken cancellationToken) {
		await this._lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			if (!this._isRunRequested) {
				return;
			}
			await this.StopServerAsync().ConfigureAwait(false);
			await this.StartServerAsync().ConfigureAwait(false);
		} finally {
			this._lifecycleLock.Release();
		}
	}

	/// <summary>
	/// 現在の設定でサーバーを開始します。失敗した場合は状態を <see cref="WebViewerServerState.Failed"/> にし、理由を表示用に記録します。
	/// <see cref="_lifecycleLock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <returns>処理を表すタスク</returns>
	private async Task StartServerAsync() {
		var port = this._config.Port.Value;
		if (!WebViewerConfigModel.IsValidPort(port)) {
			this.SetFailed(this._stringProvider.GetString("WebViewer_Error_InvalidPort", WebViewerConfigModel.MinPort, WebViewerConfigModel.MaxPort));
			return;
		}

		var useHttps = this._config.UseHttps.Value;
		var certificate = useHttps ? this.FindCertificate(this._config.CertificateThumbprint.Value) : null;
		if (useHttps && certificate == null) {
			this.SetFailed(this._stringProvider.GetString("WebViewer_Error_CertificateMissing"));
			return;
		}

		this._errorMessage.Value = null;
		this._state.Value = WebViewerServerState.Starting;
		try {
			// 画面の文言は要求ごとではなく、開始時に表示言語で一度だけ解決する
			var context = new WebViewerServerContext(
				this._accessControl,
				this._activityMonitor,
				this._deviceTracker,
				this._repository,
				this._suggestions,
				this._library,
				this._sortCatalog,
				this._imageConverter,
				this._pageReader,
				this._videoTranscoder,
				this._resumePositions,
				this._viewHistory,
				this._filePathService,
				new WebViewerLocalizedStrings(this._stringProvider),
				this._loggerFactory);
			this._imageConverter.ClearCache();
			this._videoTranscoder.ClearCache();
			this._server = await WebViewerServer.StartAsync(port, certificate, context, CancellationToken.None).ConfigureAwait(false);
			this._serverCertificate = certificate;
			this._serverCertificateInfo = certificate != null ? WebViewerCertificates.GetInfo(certificate) : null;
			certificate = null;
			this._runningPort = port;
			this._state.Value = WebViewerServerState.Running;
			this.RefreshAccessInfo();
			this._logger.LogInformation("Web ビューアを開始しました。Port={Port}, Https={Https}", port, this._serverCertificate != null);
			// 最初の再生を待たせないよう、動画の変換に使うエンコーダーの確認を先に始めておく（結果は内部で保持する）
			_ = this._videoTranscoder.GetEncoderAsync(CancellationToken.None);
		} catch (Exception ex) when (IsPortUnavailable(ex)) {
			this._logger.LogWarning(ex, "Web ビューアのポートを使用できないため開始できませんでした。Port={Port}", port);
			this.SetFailed(this._stringProvider.GetString("WebViewer_Error_PortUnavailable", port.ToString(CultureInfo.InvariantCulture)));
		} catch (Exception ex) {
			this._logger.LogError(ex, "Web ビューアを開始できませんでした。Port={Port}", port);
			this.SetFailed(this._stringProvider.GetString("WebViewer_Error_StartFailed", this._stringProvider.GetErrorMessage(ex)));
		} finally {
			// 開始に失敗した場合は、使わなかった証明書をここで破棄する
			certificate?.Dispose();
		}
	}

	/// <summary>
	/// ページをめくって読むファイルの読み出し元を作成します。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <returns>読み出し元。ページをめくれない種別の場合は <c>null</c></returns>
	private IWebViewerPageSource? CreatePageSource(WebViewerMediaRecord record) {
		return record.MediaType switch {
			MediaType.Archive => new ArchivePageSource(this._archivePageReader.CreateSession(record.FilePath), this._imageConverter),
			MediaType.Pdf => new PdfPageSource(this._pdfDocumentOperator.CreatePageRenderer(record.FilePath)),
			_ => null
		};
	}

	/// <summary>
	/// サーバーを停止します。<see cref="_lifecycleLock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <returns>処理を表すタスク</returns>
	private async Task StopServerAsync() {
		var server = this._server;
		var certificate = this._serverCertificate;
		this._server = null;
		this._serverCertificate = null;
		this._serverCertificateInfo = null;
		lock (this._accessInfoLock) {
			// 作り直している途中の接続情報が、停止したあとに公開されないようにする
			this._accessInfo.Value = null;
			this._errorMessage.Value = null;
			this._state.Value = WebViewerServerState.Stopped;
		}
		if (server == null) {
			return;
		}
		try {
			await server.DisposeAsync().ConfigureAwait(false);
			this._logger.LogInformation("Web ビューアを停止しました。");
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Web ビューアの停止中にエラーが発生しました。");
		} finally {
			certificate?.Dispose();
		}
		this._pageReader.CloseAll();
		this._imageConverter.ClearCache();
		this._videoTranscoder.ClearCache();
	}

	/// <summary>
	/// 開始に失敗した状態にします。
	/// </summary>
	/// <param name="message">表示用の理由</param>
	private void SetFailed(string message) {
		this._accessInfo.Value = null;
		this._errorMessage.Value = message;
		this._state.Value = WebViewerServerState.Failed;
	}

	/// <summary>
	/// 受け付ける Host の名前を、現在の設定に合わせて更新します。
	/// </summary>
	private void UpdateAllowedHostNames() {
		this._accessControl.SetAllowedHostNames(CreateAllowedHostNames(NormalizeHostName(this._config.HostName.Value), Environment.MachineName, GetWindowsHostName()));
	}

	/// <summary>
	/// 受け付ける Host の名前を作ります。HTTPS の自己署名証明書と同じ名前（設定したドメイン名・PC 名・<c>PC 名.local</c>・<c>localhost</c>）に、
	/// Windows の設定で付けた PC 名（ホスト名）も加えます。<see cref="Environment.MachineName"/> は 15 文字までの NetBIOS 名を返すため、
	/// PC 名が 15 文字を超えると設定で付けた名前と食い違うことがあります。
	/// </summary>
	/// <param name="hostName">設定したドメイン名（正規化済み。未設定の場合は空文字）</param>
	/// <param name="machineName">PC 名（NetBIOS 名。15 文字まで）</param>
	/// <param name="windowsHostName">Windows の設定で付けた PC 名（ホスト名）。取得できない場合は <c>null</c></param>
	/// <returns>受け付ける名前</returns>
	internal static IReadOnlyList<string> CreateAllowedHostNames(string hostName, string machineName, string? windowsHostName) {
		var names = new List<string>(WebViewerCertificates.CreateDnsNames(hostName, machineName));
		if (!string.IsNullOrWhiteSpace(windowsHostName)) {
			names.AddRange(WebViewerCertificates.CreateDnsNames(string.Empty, windowsHostName));
		}
		return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	/// <summary>
	/// Windows の設定で付けたこの PC の名前（ホスト名）を取得します。
	/// </summary>
	/// <returns>ホスト名。取得できない場合は <c>null</c></returns>
	private static string? GetWindowsHostName() {
		try {
			return Dns.GetHostName();
		} catch (SocketException) {
			return null;
		}
	}

	/// <summary>
	/// 稼働中であれば、現在の IP アドレス・設定・アクセストークン・PIN で接続情報を作り直します。
	/// </summary>
	private void RefreshAccessInfo() {
		lock (this._accessInfoLock) {
			if (this._state.Value != WebViewerServerState.Running) {
				return;
			}
			try {
				var hosts = CreateHosts(this._config.HostName.Value, LocalNetworkAddresses.GetLanIPv4Addresses());
				this._accessInfo.Value = CreateAccessInfo(
					this._runningPort,
					this._serverCertificateInfo,
					hosts,
					this._config.QrCodeHost.Value,
					this._accessControl.IsPinRequired,
					this._accessControl.AccessToken,
					this._accessControl.Pin);
			} catch (Exception ex) {
				this._logger.LogWarning(ex, "Web ビューアの接続情報を作成できませんでした。");
			}
		}
	}

	/// <summary>
	/// 接続先として案内するホストを作ります。
	/// </summary>
	/// <param name="hostName">設定したドメイン名（正しくない場合は使わない）</param>
	/// <param name="lanAddresses">この PC の LAN 内 IP アドレス（優先する順）</param>
	/// <returns>ホスト（設定したドメイン名、IP アドレスの順）</returns>
	internal static IReadOnlyList<string> CreateHosts(string hostName, IEnumerable<IPAddress> lanAddresses) {
		var hosts = new List<string>();
		var normalized = NormalizeHostName(hostName);
		if (normalized.Length > 0) {
			hosts.Add(normalized);
		}
		hosts.AddRange(lanAddresses.Select(x => x.ToString()));
		return hosts.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	/// <summary>
	/// 接続情報を作成します。
	/// </summary>
	/// <param name="port">待ち受けポート番号</param>
	/// <param name="certificate">HTTPS で使っている証明書の情報。HTTP の場合は <c>null</c></param>
	/// <param name="hosts">接続先として案内するホスト（優先する順）</param>
	/// <param name="preferredQrCodeHost">QR コードに使うよう設定したホスト。<paramref name="hosts"/> にない場合は先頭のホストを使う</param>
	/// <param name="isPinRequired">閲覧に PIN が必要かどうか</param>
	/// <param name="accessToken">アクセストークン</param>
	/// <param name="pin">PIN</param>
	/// <returns>接続情報</returns>
	internal static WebViewerAccessInfo CreateAccessInfo(
		int port,
		WebViewerCertificateInfo? certificate,
		IReadOnlyList<string> hosts,
		string preferredQrCodeHost,
		bool isPinRequired,
		string accessToken,
		string pin) {
		var useHttps = certificate != null;
		var scheme = useHttps ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
		// 標準のポート番号（HTTP は 80、HTTPS は 443）の場合は、URL にポート番号を書かない
		var isDefaultPort = port == (useHttps ? WebViewerConfigModel.HttpsDefaultPort : WebViewerConfigModel.HttpDefaultPort);
		var portPart = isDefaultPort ? string.Empty : string.Create(CultureInfo.InvariantCulture, $":{port}");
		var baseUrls = hosts
			.Select(x => $"{scheme}://{x}{portPart}/")
			.ToList();
		var qrIndex = hosts.ToList().FindIndex(x => x.Equals(preferredQrCodeHost, StringComparison.OrdinalIgnoreCase));
		if (qrIndex < 0 && hosts.Count > 0) {
			qrIndex = 0;
		}
		var qrCodeHost = qrIndex >= 0 ? hosts[qrIndex] : null;
		string? qrCodeUrl = null;
		if (qrIndex >= 0) {
			// PIN が必須の場合だけ、読み取った端末がそのままログインできるようアクセストークンを含める
			qrCodeUrl = isPinRequired
				? $"{baseUrls[qrIndex]}?{WebViewerRoutes.TokenQueryName}={Uri.EscapeDataString(accessToken)}"
				: baseUrls[qrIndex];
		}
		var qrCodePng = qrCodeUrl != null ? QrCodeImageGenerator.CreatePng(qrCodeUrl) : null;
		var isCovered = certificate == null || qrCodeHost == null || WebViewerCertificates.Covers(certificate, qrCodeHost);
		return new WebViewerAccessInfo(port, useHttps, hosts, qrCodeHost, baseUrls, qrCodeUrl, qrCodePng, isPinRequired, pin, isCovered);
	}

	/// <summary>
	/// ポートが他のアプリに使われている、または OS に予約されているために待ち受けを開始できなかったかどうかを判定します。
	/// </summary>
	/// <param name="exception">発生した例外</param>
	/// <returns>ポートを使用できなかった場合は true</returns>
	internal static bool IsPortUnavailable(Exception exception) {
		return exception is AddressInUseException
			|| exception is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse or SocketError.AccessDenied }
			|| (exception.InnerException is { } inner && IsPortUnavailable(inner));
	}

	/// <summary>
	/// 設定のドメイン名をそろえます。正しくない場合は空文字にします。
	/// </summary>
	/// <param name="hostName">設定のドメイン名</param>
	/// <returns>そろえたドメイン名</returns>
	private static string NormalizeHostName(string hostName) {
		return WebViewerConfigModel.TryNormalizeHostName(hostName, out var normalized) ? normalized : string.Empty;
	}

	/// <summary>
	/// 証明書ストアから証明書を探します。ストアを開けない場合も <c>null</c> を返します。
	/// </summary>
	/// <param name="thumbprint">拇印</param>
	/// <returns>秘密鍵付きの証明書。見つからない場合は <c>null</c></returns>
	private X509Certificate2? FindCertificate(string thumbprint) {
		try {
			return this._certificateStore.Find(thumbprint);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Web ビューアの証明書を証明書ストアから読み込めませんでした。Thumbprint={Thumbprint}", thumbprint);
			return null;
		}
	}

	/// <summary>
	/// 設定の証明書の情報を読み込みます。
	/// </summary>
	/// <param name="thumbprint">拇印</param>
	private void LoadCertificateInfo(string thumbprint) {
		using var certificate = this.FindCertificate(thumbprint);
		this._certificate.Value = certificate != null ? WebViewerCertificates.GetInfo(certificate) : null;
	}

	/// <summary>
	/// 証明書のファイルを読み込みます。
	/// </summary>
	/// <param name="certificatePath">証明書のファイルのパス</param>
	/// <param name="privateKeyPath">秘密鍵のファイルのパス。ない場合は <c>null</c></param>
	/// <param name="password">ファイルのパスワード。ない場合は <c>null</c> または空文字</param>
	/// <returns>秘密鍵付きの証明書</returns>
	/// <exception cref="InvalidOperationException">読み込めなかった場合（表示用のメッセージ付き）</exception>
	private X509Certificate2 LoadCertificateFile(string certificatePath, string? privateKeyPath, string? password) {
		try {
			return WebViewerCertificates.LoadFromFile(certificatePath, privateKeyPath, string.IsNullOrEmpty(password) ? null : password);
		} catch (WebViewerCertificateException ex) {
			this._logger.LogWarning(ex, "Web ビューアの証明書を読み込めませんでした。Path={Path}", certificatePath);
			throw new InvalidOperationException(this.GetCertificateErrorMessage(ex.Error), ex);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "Web ビューアの証明書のファイルを開けませんでした。Path={Path}", certificatePath);
			throw new InvalidOperationException(this.GetCertificateErrorMessage(WebViewerCertificateError.InvalidFileOrPassword), ex);
		}
	}

	/// <summary>
	/// 証明書を証明書ストアに保存します。
	/// </summary>
	/// <param name="certificate">秘密鍵付きの証明書</param>
	/// <returns>保存した証明書の拇印</returns>
	/// <exception cref="InvalidOperationException">保存できなかった場合（表示用のメッセージ付き）</exception>
	private string Install(X509Certificate2 certificate) {
		try {
			return this._certificateStore.Install(certificate);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Web ビューアの証明書を証明書ストアに保存できませんでした。");
			throw new InvalidOperationException(this._stringProvider.GetString("WebViewer_Error_CertificateStoreFailed", this._stringProvider.GetErrorMessage(ex)), ex);
		}
	}

	/// <summary>
	/// 保存した証明書を HTTPS で使う証明書に設定し、MediaDeck が以前に保存した証明書を削除します。
	/// </summary>
	/// <param name="thumbprint">保存した証明書の拇印</param>
	/// <returns>設定した証明書の情報</returns>
	private WebViewerCertificateInfo SelectCertificate(string thumbprint) {
		var previous = this._config.CertificateThumbprint.Value;
		this._config.CertificateThumbprint.Value = thumbprint;
		// 同じ拇印で設定し直した場合も、画面の表示を最新にする
		this.LoadCertificateInfo(thumbprint);
		// 削除した直後に異常終了しても、次の起動で削除済みの証明書を探すことにならないよう、設定を保存できてから以前の証明書を削除する
		var isSaved = this._configStore.Save();
		if (!string.IsNullOrEmpty(previous) && !previous.Equals(thumbprint, StringComparison.OrdinalIgnoreCase)) {
			if (isSaved) {
				this.RemovePreviousCertificate(previous);
			} else {
				this._logger.LogWarning("設定を保存できなかったため、以前の Web ビューアの証明書を残します。Thumbprint={Thumbprint}", previous);
			}
		}
		return this._certificate.Value ?? throw new InvalidOperationException(this._stringProvider.GetString("WebViewer_Error_CertificateMissing"));
	}

	/// <summary>
	/// MediaDeck が以前に保存した証明書を削除します。削除できなくても例外は送出しません。
	/// </summary>
	/// <param name="thumbprint">以前の証明書の拇印</param>
	private void RemovePreviousCertificate(string thumbprint) {
		try {
			this._certificateStore.RemoveIfOwned(thumbprint);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "以前の Web ビューアの証明書を削除できませんでした。Thumbprint={Thumbprint}", thumbprint);
		}
	}

	/// <summary>
	/// 証明書を使えなかった理由の表示用のメッセージを取得します。
	/// </summary>
	/// <param name="error">理由</param>
	/// <returns>表示用のメッセージ</returns>
	private string GetCertificateErrorMessage(WebViewerCertificateError error) {
		return error switch {
			WebViewerCertificateError.FileTooLarge => this._stringProvider.GetString("WebViewer_Error_CertificateFileTooLarge"),
			WebViewerCertificateError.NoPrivateKey => this._stringProvider.GetString("WebViewer_Error_CertificateNoPrivateKey"),
			WebViewerCertificateError.PasswordRequired => this._stringProvider.GetString("WebViewer_Error_CertificatePasswordRequired"),
			_ => this._stringProvider.GetString("WebViewer_Error_CertificateInvalid"),
		};
	}

	/// <summary>
	/// IP アドレスが変わったときに接続情報を作り直します。
	/// </summary>
	/// <param name="sender">イベントの送信元</param>
	/// <param name="e">イベントの引数</param>
	private void OnNetworkAddressChanged(object? sender, EventArgs e) {
		this.RefreshAccessInfo();
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			// 通常は終了処理で StopAsync 済み。終了処理を通らなかった場合もポートを開いたままにしないよう停止する
			var server = Interlocked.Exchange(ref this._server, null);
			if (server != null) {
				try {
					server.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(3));
				} catch (Exception ex) {
					this._logger.LogWarning(ex, "破棄時の Web ビューアの停止中にエラーが発生しました。");
				}
			}
			var certificate = Interlocked.Exchange(ref this._serverCertificate, null);
			certificate?.Dispose();
		}
		base.Dispose(disposing);
	}
}