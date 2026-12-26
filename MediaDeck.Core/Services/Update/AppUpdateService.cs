using System.Globalization;
using System.Text.Json;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Objects;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Update;

/// <summary>
/// GitHub Releases を参照してアプリケーションの更新確認を行うサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IAppUpdateService))]
public class AppUpdateService : ServiceBase, IAppUpdateService {
	/// <summary>
	/// GitHub 最新リリース取得APIのデフォルトURL
	/// </summary>
	public const string DefaultLatestReleaseApiUrl = AppLinkConstants.LatestReleaseApiUrl;

	/// <summary>
	/// リリース一覧ページのフォールバックURL
	/// </summary>
	public const string FallbackReleasesPageUrl = AppLinkConstants.ReleasesPageUrl;

	/// <summary>
	/// Microsoft Store 製品ページのURI
	/// </summary>
	public const string MicrosoftStoreProductUri = AppLinkConstants.MicrosoftStoreProductUri;

	/// <summary>
	/// 表示言語の CHANGELOG の取得を待つ上限。更新の通知が遅れないよう、超えたら英語の更新内容を使う
	/// </summary>
	private static readonly TimeSpan _changelogTimeout = TimeSpan.FromSeconds(5);

	private readonly IAppEnvironmentService _appEnvironmentService;
	private readonly IUpdatePackageInstaller _updatePackageInstaller;
	private readonly ILogger<AppUpdateService> _logger;
	private readonly HttpClient _httpClient;
	private readonly string _endpointUrl;
	private readonly SemaphoreSlim _checkLock;
	private readonly SemaphoreSlim _installLock;
	private readonly Lock _ctsSync = new();
	private readonly ReactiveProperty<AppUpdateInfo?> _availableUpdate;
	private readonly ReactiveProperty<bool> _isChecking;
	private readonly ReactiveProperty<AppUpdateInstallState> _installState;
	private readonly ReactiveProperty<int> _downloadProgress;
	private readonly ReactiveProperty<AppUpdateFailureReason> _failureReason;
	private CancellationTokenSource? _activeInstallCts;

	/// <summary>
	/// <see cref="AppUpdateService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appEnvironmentService">アプリケーション環境サービス</param>
	/// <param name="updatePackageInstaller">更新パッケージインストーラー</param>
	/// <param name="logger">ロガー</param>
	public AppUpdateService(
		IAppEnvironmentService appEnvironmentService,
		IUpdatePackageInstaller updatePackageInstaller,
		ILogger<AppUpdateService> logger)
		: this(appEnvironmentService, updatePackageInstaller, logger, DefaultLatestReleaseApiUrl, null) {
	}

	/// <summary>
	/// 単体テスト用に <see cref="HttpMessageHandler"/> および取得先URLを指定して <see cref="AppUpdateService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appEnvironmentService">アプリケーション環境サービス</param>
	/// <param name="logger">ロガー</param>
	/// <param name="httpMessageHandler">HTTPメッセージハンドラー</param>
	/// <param name="endpointUrl">最新リリースAPIのURL</param>
	/// <param name="updatePackageInstaller">差し替え用の更新パッケージインストーラー（省略時は非対応スタブ）</param>
	internal AppUpdateService(
		IAppEnvironmentService appEnvironmentService,
		ILogger<AppUpdateService> logger,
		HttpMessageHandler httpMessageHandler,
		string endpointUrl = DefaultLatestReleaseApiUrl,
		IUpdatePackageInstaller? updatePackageInstaller = null)
		: this(appEnvironmentService, updatePackageInstaller ?? NoOpUpdatePackageInstaller.Instance, logger, endpointUrl, httpMessageHandler) {
	}

	/// <summary>
	/// 共通のコンストラクタ初期化を行います。
	/// </summary>
	/// <param name="appEnvironmentService">アプリケーション環境サービス</param>
	/// <param name="updatePackageInstaller">更新パッケージインストーラー</param>
	/// <param name="logger">ロガー</param>
	/// <param name="endpointUrl">最新リリースAPIのURL</param>
	/// <param name="httpMessageHandler">HTTPメッセージハンドラー</param>
	private AppUpdateService(
		IAppEnvironmentService appEnvironmentService,
		IUpdatePackageInstaller updatePackageInstaller,
		ILogger<AppUpdateService> logger,
		string endpointUrl,
		HttpMessageHandler? httpMessageHandler) {
		this._appEnvironmentService = appEnvironmentService;
		this._updatePackageInstaller = updatePackageInstaller;
		this._logger = logger;
		this._endpointUrl = endpointUrl;
		this._httpClient = CreateHttpClient(appEnvironmentService.CurrentVersion, httpMessageHandler).AddTo(this.CompositeDisposable);
		this._checkLock = new SemaphoreSlim(1, 1).AddTo(this.CompositeDisposable);
		this._installLock = new SemaphoreSlim(1, 1).AddTo(this.CompositeDisposable);
		this._availableUpdate = new ReactiveProperty<AppUpdateInfo?>(null).AddTo(this.CompositeDisposable);
		this._isChecking = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._installState = new ReactiveProperty<AppUpdateInstallState>(AppUpdateInstallState.Idle).AddTo(this.CompositeDisposable);
		this._downloadProgress = new ReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this._failureReason = new ReactiveProperty<AppUpdateFailureReason>(AppUpdateFailureReason.None).AddTo(this.CompositeDisposable);
		this.AvailableUpdate = this._availableUpdate.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.IsChecking = this._isChecking.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.InstallState = this._installState.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.DownloadProgress = this._downloadProgress.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.FailureReason = this._failureReason.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<AppUpdateInfo?> AvailableUpdate {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<bool> IsChecking {
		get;
	}

	/// <inheritdoc />
	public bool IsUpdateCheckSupported {
		get {
			return this._appEnvironmentService.IsUnpackaged || this._updatePackageInstaller.IsAutoUpdateInstalled;
		}
	}

	/// <inheritdoc />
	public bool IsAutoUpdateSupported {
		get {
			return this._updatePackageInstaller.IsAutoUpdateInstalled;
		}
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<AppUpdateInstallState> InstallState {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<int> DownloadProgress {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<AppUpdateFailureReason> FailureReason {
		get;
	}

	/// <summary>
	/// 更新のダウンロード・適用を実行中、または適用を終えて再起動待ちかどうかを取得します。
	/// </summary>
	private bool IsInstalling {
		get {
			return this._installState.Value is AppUpdateInstallState.Downloading or AppUpdateInstallState.Applying or AppUpdateInstallState.RestartPending;
		}
	}

	/// <inheritdoc />
	public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default) {
		if (!this.IsUpdateCheckSupported) {
			return new UpdateCheckResult(UpdateCheckStatus.NotSupported);
		}

		if (this.DisposeState != DisposeState.NotDisposed) {
			return new UpdateCheckResult(UpdateCheckStatus.Failed);
		}

		// ダウンロード・適用中に確認し直すと対象の更新が入れ替わりうるため、確認せず現在の結果を返す
		if (this.IsInstalling) {
			var current = this._availableUpdate.Value;
			return current != null
				? new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, current)
				: new UpdateCheckResult(UpdateCheckStatus.UpToDate);
		}

		var lockAcquired = false;
		try {
			await this._checkLock.WaitAsync(cancellationToken).ConfigureAwait(false);
			lockAcquired = true;

			if (this.DisposeState != DisposeState.NotDisposed) {
				return new UpdateCheckResult(UpdateCheckStatus.Failed);
			}

			this._isChecking.Value = true;

			if (this.IsAutoUpdateSupported) {
				return await this.CheckForUpdatesWithInstallerAsync(cancellationToken).ConfigureAwait(false);
			}

			return await this.CheckForUpdatesWithGitHubApiAsync(cancellationToken).ConfigureAwait(false);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (ObjectDisposedException) {
			return new UpdateCheckResult(UpdateCheckStatus.Failed);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "アップデート確認中にエラーが発生しました。");
			return new UpdateCheckResult(UpdateCheckStatus.Failed, FailureReason: ClassifyFailure(ex));
		} finally {
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._isChecking.Value = false;
			}
			if (lockAcquired) {
				try {
					this._checkLock.Release();
				} catch (ObjectDisposedException) {
					// 破棄済みの場合の解放は無視する
				}
			}
		}
	}

	/// <inheritdoc />
	public async Task<UpdateInstallResult> DownloadAndApplyUpdateAsync(CancellationToken cancellationToken = default) {
		if (!this.IsAutoUpdateSupported) {
			return new UpdateInstallResult(UpdateInstallStatus.NotSupported);
		}

		if (this.DisposeState != DisposeState.NotDisposed) {
			return new UpdateInstallResult(UpdateInstallStatus.Failed);
		}

		// 適用済みで再起動を待っている間は、同じ更新を再びダウンロード・適用しない
		if (this._installState.Value == AppUpdateInstallState.RestartPending) {
			return new UpdateInstallResult(UpdateInstallStatus.NotAvailable);
		}

		if (!await this._installLock.WaitAsync(0, cancellationToken).ConfigureAwait(false)) {
			// 失敗ではないため状態は変えない。進行中の更新の状態は InstallState で表示されている
			return new UpdateInstallResult(UpdateInstallStatus.AlreadyInProgress);
		}

		using var installCts = new CancellationTokenSource();
		lock (this._ctsSync) {
			this._activeInstallCts = installCts;
		}

		try {
			using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, installCts.Token);

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._downloadProgress.Value = 0;
				this._failureReason.Value = AppUpdateFailureReason.None;
				this._installState.Value = AppUpdateInstallState.Downloading;
			}

			var downloadedUpdate = await this._updatePackageInstaller.DownloadUpdatesAsync(
				progress => {
					if (this.DisposeState == DisposeState.NotDisposed) {
						this._downloadProgress.Value = Math.Clamp(progress, 0, 100);
					}
				},
				linkedCts.Token).ConfigureAwait(false);

			linkedCts.Token.ThrowIfCancellationRequested();

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._downloadProgress.Value = 100;
				this._installState.Value = AppUpdateInstallState.Applying;
			}

			await this._updatePackageInstaller.ApplyUpdatesAndRestartAsync(downloadedUpdate, linkedCts.Token).ConfigureAwait(false);

			// 通常はこのあとプロセスが終了するが、終了しなかった場合に「適用中」のまま操作できなくならないよう再起動待ちへ移す
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._installState.Value = AppUpdateInstallState.RestartPending;
			}
			return new UpdateInstallResult(UpdateInstallStatus.AppliedAndRestarting);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._downloadProgress.Value = 0;
				this._installState.Value = AppUpdateInstallState.Idle;
			}
			throw;
		} catch (OperationCanceledException ex) when (installCts.IsCancellationRequested || (ex.InnerException is not TimeoutException)) {
			// HttpClient の時間切れもこの例外になるが、利用者が中断したのではないため、通信の失敗として下で扱う
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._downloadProgress.Value = 0;
				this._installState.Value = AppUpdateInstallState.Idle;
			}
			return new UpdateInstallResult(UpdateInstallStatus.Canceled);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "アップデートのダウンロードまたは適用に失敗しました。");
			if (this.DisposeState == DisposeState.NotDisposed) {
				// 理由を先に設定し、状態の変化を受けた画面が理由に応じた文言を出せるようにする
				this._failureReason.Value = ClassifyFailure(ex);
				this._installState.Value = AppUpdateInstallState.Failed;
			}
			return new UpdateInstallResult(UpdateInstallStatus.Failed);
		} finally {
			lock (this._ctsSync) {
				if (ReferenceEquals(this._activeInstallCts, installCts)) {
					this._activeInstallCts = null;
				}
			}

			try {
				this._installLock.Release();
			} catch (ObjectDisposedException) {
				// 破棄済みの場合の解放は無視する
			}
		}
	}

	/// <inheritdoc />
	public void CancelInstall() {
		lock (this._ctsSync) {
			try {
				this._activeInstallCts?.Cancel();
			} catch (ObjectDisposedException) {
				// 既に破棄されている場合は無視する
			}
		}
	}

	/// <summary>
	/// Velopack や Microsoft Store 等のパッケージインストーラー経由で更新を確認し、GitHub Releases API からメタデータを補完します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新確認の結果</returns>
	private async Task<UpdateCheckResult> CheckForUpdatesWithInstallerAsync(CancellationToken cancellationToken) {
		var packageInfo = await this._updatePackageInstaller.CheckForUpdatesAsync(cancellationToken).ConfigureAwait(false);
		if (packageInfo == null) {
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._availableUpdate.Value = null;
			}
			return new UpdateCheckResult(UpdateCheckStatus.UpToDate);
		}

		var normalizedCurrent = NormalizeVersion(this._appEnvironmentService.CurrentVersion);
		var currentVersionText = FormatVersion(normalizedCurrent);
		AppUpdateInfo updateInfo;

		if (packageInfo.Version != null) {
			// 新しいかどうかはインストーラー（Velopack / Store）が自身の管理するバージョンで判定済みのため、ここでは比べ直さない。
			// アプリのアセンブリバージョンと比べると、プレリリース表記の丸めなどで正しい更新を「最新」と誤判定しうる。
			var normalizedLatest = NormalizeVersion(packageInfo.Version);
			var release = await this.TryFetchMatchingGitHubReleaseAsync(normalizedLatest, cancellationToken).ConfigureAwait(false);

			var tagName = (release != null) && !string.IsNullOrWhiteSpace(release.TagName)
				? release.TagName.Trim()
				: !string.IsNullOrWhiteSpace(packageInfo.VersionText)
					? $"v{packageInfo.VersionText}"
					: $"v{FormatVersion(normalizedLatest)}";
			updateInfo = CreateUpdateInfo(
				release,
				tagName,
				FormatVersion(normalizedLatest),
				currentVersionText,
				$"Release {tagName}",
				packageInfo,
				$"{FallbackReleasesPageUrl}/tag/{tagName}");
		} else {
			var (release, normalizedLatest) = await this.TryFetchNewerGitHubReleaseAsync(normalizedCurrent, cancellationToken).ConfigureAwait(false);
			if ((release != null) && (normalizedLatest != null)) {
				var tagName = release.TagName!.Trim();
				updateInfo = CreateUpdateInfo(release, tagName, FormatVersion(normalizedLatest), currentVersionText, tagName, packageInfo, FallbackReleasesPageUrl);
			} else {
				updateInfo = CreateUpdateInfo(null, string.Empty, string.Empty, currentVersionText, string.Empty, packageInfo, FallbackReleasesPageUrl);
			}
		}
		updateInfo = await this.LocalizeReleaseNotesAsync(updateInfo, cancellationToken).ConfigureAwait(false);

		if (this.DisposeState == DisposeState.NotDisposed) {
			this._availableUpdate.Value = updateInfo;
		}
		return new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, updateInfo);
	}

	/// <summary>
	/// 更新情報を組み立てます。インストーラーが渡した情報（リリースノート・ダウンロードページ）を優先し、足りない部分を GitHub のリリースで補う。
	/// </summary>
	/// <param name="release">補完に使う GitHub のリリース（取得できなかった場合は <c>null</c>）</param>
	/// <param name="tagName">タグ名</param>
	/// <param name="versionText">更新先バージョンの表示用文字列</param>
	/// <param name="currentVersionText">現在バージョンの表示用文字列</param>
	/// <param name="fallbackReleaseName">リリース名が取得できない場合に使う名前</param>
	/// <param name="packageInfo">インストーラーから取得した更新パッケージ情報（GitHub API のみで確認した場合は <c>null</c>）</param>
	/// <param name="fallbackHtmlUrl">リリースもダウンロードページも無い場合に開くページの URL</param>
	/// <returns>更新情報</returns>
	private static AppUpdateInfo CreateUpdateInfo(
		GitHubReleaseResponse? release,
		string tagName,
		string versionText,
		string currentVersionText,
		string fallbackReleaseName,
		UpdatePackageInfo? packageInfo,
		string fallbackHtmlUrl) {
		var releaseName = (release != null) && !string.IsNullOrWhiteSpace(release.Name)
			? release.Name.Trim()
			: fallbackReleaseName;
		var packageNotes = packageInfo?.ReleaseNotes;
		var releaseNotes = !string.IsNullOrWhiteSpace(packageNotes)
			? packageNotes.Trim()
			: release?.Body?.Trim() ?? string.Empty;
		var customDownloadPageUrl = packageInfo?.CustomDownloadPageUrl;
		var htmlUrl = !string.IsNullOrWhiteSpace(customDownloadPageUrl)
			? ResolveSafeDownloadUrl(customDownloadPageUrl)
			: release != null
				? ResolveSafeHtmlUrl(release.HtmlUrl)
				: fallbackHtmlUrl;

		return new AppUpdateInfo {
			TagName = tagName,
			VersionText = versionText,
			CurrentVersionText = currentVersionText,
			ReleaseName = releaseName,
			ReleaseNotes = releaseNotes,
			HtmlUrl = htmlUrl,
			PublishedAt = release?.PublishedAt
		};
	}

	/// <summary>
	/// 更新内容をアプリの表示言語のものに置き換えます。
	/// </summary>
	/// <remarks>
	/// リリースノートに載っている言語はそこから取り出し、載っていない言語は更新先の版の CHANGELOG を取得する。取得できない場合は英語にする。
	/// </remarks>
	/// <param name="updateInfo">更新情報</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新内容を表示言語にした更新情報</returns>
	private async Task<AppUpdateInfo> LocalizeReleaseNotesAsync(AppUpdateInfo updateInfo, CancellationToken cancellationToken) {
		var language = ReleaseNotesLocalizer.ResolveLanguage(CultureInfo.CurrentUICulture);
		var translatedNotes = ReleaseNotesLocalizer.RequiresChangelog(updateInfo.ReleaseNotes, language) && !string.IsNullOrEmpty(updateInfo.TagName)
			? await this.TryFetchTranslatedNotesAsync(updateInfo.TagName, language, cancellationToken).ConfigureAwait(false)
			: null;

		return updateInfo with {
			ReleaseNotes = translatedNotes ?? ReleaseNotesLocalizer.SelectLanguage(updateInfo.ReleaseNotes, language)
		};
	}

	/// <summary>
	/// 指定した言語の CHANGELOG から、更新先の版の更新内容をベストエフォートで取得します。
	/// </summary>
	/// <param name="tagName">更新先の版のタグ名</param>
	/// <param name="language">CHANGELOG の言語</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新内容（取得できない、またはその版が載っていない場合は <see langword="null"/>）</returns>
	private async Task<string?> TryFetchTranslatedNotesAsync(string tagName, string language, CancellationToken cancellationToken) {
		try {
			using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeoutCts.CancelAfter(_changelogTimeout);
			var changelog = await this._httpClient.GetStringAsync(ReleaseNotesLocalizer.BuildChangelogUrl(tagName, language), timeoutCts.Token).ConfigureAwait(false);
			return ReleaseNotesLocalizer.ExtractVersion(changelog, tagName);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogDebug(ex, "表示言語の更新内容を取得できなかったため、英語の更新内容を使用します。Language: {Language}", language);
			return null;
		}
	}

	/// <summary>
	/// GitHub Releases API のみを使用して更新を確認します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新確認の結果</returns>
	private async Task<UpdateCheckResult> CheckForUpdatesWithGitHubApiAsync(CancellationToken cancellationToken) {
		var release = await this.FetchGitHubReleaseAsync(cancellationToken).ConfigureAwait(false);
		if (release == null) {
			return new UpdateCheckResult(UpdateCheckStatus.Failed, FailureReason: AppUpdateFailureReason.Unknown);
		}

		if (!TryParseVersion(release.TagName, out var latestVersion) || (latestVersion == null)) {
			this._logger.LogWarning("リリースのタグ名をバージョンとして解析できませんでした。TagName: {TagName}", release.TagName);
			return new UpdateCheckResult(UpdateCheckStatus.Failed, FailureReason: AppUpdateFailureReason.Unknown);
		}

		var normalizedCurrent = NormalizeVersion(this._appEnvironmentService.CurrentVersion);
		var normalizedLatest = NormalizeVersion(latestVersion);

		if (normalizedLatest > normalizedCurrent) {
			var tagName = release.TagName!.Trim();
			var updateInfo = CreateUpdateInfo(
				release,
				tagName,
				FormatVersion(normalizedLatest),
				FormatVersion(normalizedCurrent),
				tagName,
				null,
				FallbackReleasesPageUrl);
			updateInfo = await this.LocalizeReleaseNotesAsync(updateInfo, cancellationToken).ConfigureAwait(false);

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._availableUpdate.Value = updateInfo;
			}
			return new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, updateInfo);
		}

		if (this.DisposeState == DisposeState.NotDisposed) {
			this._availableUpdate.Value = null;
		}
		return new UpdateCheckResult(UpdateCheckStatus.UpToDate);
	}

	/// <summary>
	/// GitHub Releases API から最新リリース情報を取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>有効な最新リリース情報（取得失敗または対象外の場合は <c>null</c>）</returns>
	private Task<GitHubReleaseResponse?> FetchGitHubReleaseAsync(CancellationToken cancellationToken) {
		return this.FetchGitHubReleaseAsync(this._endpointUrl, cancellationToken);
	}

	/// <summary>
	/// GitHub Releases API の指定URLからリリース情報を取得します。
	/// </summary>
	/// <param name="url">リリース情報を取得するAPIのURL</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>有効なリリース情報（取得失敗または対象外の場合は <c>null</c>）</returns>
	private async Task<GitHubReleaseResponse?> FetchGitHubReleaseAsync(string url, CancellationToken cancellationToken) {
		using var request = new HttpRequestMessage(HttpMethod.Get, url);
		request.Headers.Accept.ParseAdd("application/vnd.github+json");

		using var response = await this._httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
		if (!response.IsSuccessStatusCode) {
			// 呼び出し元で失敗の理由（利用回数の上限など）を判定できるよう、ステータスコード付きの例外にする
			throw new HttpRequestException($"GitHub Releases API returned {(int)response.StatusCode}.", null, response.StatusCode);
		}

		var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
		var release = JsonSerializer.Deserialize(json, GitHubReleaseJsonSerializerContext.Default.GitHubReleaseResponse);
		if ((release == null) || release.Draft || release.Prerelease) {
			this._logger.LogWarning("有効なリリース情報を取得できませんでした。");
			return null;
		}

		return release;
	}

	/// <summary>
	/// 指定バージョンと一致する GitHub リリース情報をベストエフォートで取得します。
	/// </summary>
	/// <param name="expectedVersion">期待する正規化済みバージョン</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>一致するリリース情報（取得できない場合は <c>null</c>）</returns>
	private async Task<GitHubReleaseResponse?> TryFetchMatchingGitHubReleaseAsync(Version expectedVersion, CancellationToken cancellationToken) {
		try {
			var latest = await this.FetchGitHubReleaseAsync(cancellationToken).ConfigureAwait(false);
			if (IsReleaseOfVersion(latest, expectedVersion)) {
				return latest;
			}

			// 最新リリースと一致しない（Store の審査待ちで最新より古い版が配信される場合など）ときは、その版のタグのリリースを取得する
			var tagUrl = BuildTagReleaseApiUrl(this._endpointUrl, $"v{FormatVersion(expectedVersion)}");
			if (tagUrl == null) {
				return null;
			}

			var tagged = await this.FetchGitHubReleaseAsync(tagUrl, cancellationToken).ConfigureAwait(false);
			return IsReleaseOfVersion(tagged, expectedVersion) ? tagged : null;
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogDebug(ex, "GitHub Releases からのメタデータ補完に失敗したため、パッケージ情報へフォールバックします。");
			return null;
		}
	}

	/// <summary>
	/// 現在のバージョンより新しい GitHub リリース情報をベストエフォートで取得します。
	/// </summary>
	/// <param name="normalizedCurrent">正規化済みの現在バージョン</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>現在より新しいリリース情報と正規化済みバージョン（取得できない場合は <c>(null, null)</c>）</returns>
	private async Task<(GitHubReleaseResponse? Release, Version? NormalizedVersion)> TryFetchNewerGitHubReleaseAsync(
		Version normalizedCurrent,
		CancellationToken cancellationToken) {
		try {
			var release = await this.FetchGitHubReleaseAsync(cancellationToken).ConfigureAwait(false);
			if (release == null) {
				return (null, null);
			}

			if (!TryParseVersion(release.TagName, out var ghVersion) || (ghVersion == null)) {
				return (null, null);
			}

			var normalizedVersion = NormalizeVersion(ghVersion);
			return normalizedVersion > normalizedCurrent
				? (release, normalizedVersion)
				: (null, null);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogDebug(ex, "GitHub Releases からのメタデータ補完に失敗したため、フォールバック情報を使用します。");
			return (null, null);
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			lock (this._ctsSync) {
				if (this._activeInstallCts != null) {
					try {
						this._activeInstallCts.Cancel();
					} catch (ObjectDisposedException) {
						// 既に破棄されている場合は無視する
					}
					this._activeInstallCts.Dispose();
					this._activeInstallCts = null;
				}
			}
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// タグ文字列（例: <c>v1.2.0</c>）からバージョンを解析します。
	/// プレリリース表記（ハイフンを含むタグ）は対象外とします。
	/// </summary>
	/// <param name="tagName">解析対象のタグ名</param>
	/// <param name="version">解析されたバージョン</param>
	/// <returns>解析に成功した場合は <c>true</c></returns>
	internal static bool TryParseVersion(string? tagName, out Version? version) {
		version = null;
		if (string.IsNullOrWhiteSpace(tagName)) {
			return false;
		}

		var trimmed = tagName.Trim();
		if (trimmed.StartsWith('v') || trimmed.StartsWith('V')) {
			trimmed = trimmed[1..];
		}

		var plusIndex = trimmed.IndexOf('+');
		if (plusIndex >= 0) {
			trimmed = trimmed[..plusIndex];
		}

		if (trimmed.Contains('-')) {
			return false;
		}

		if (!Version.TryParse(trimmed, out var parsed)) {
			return false;
		}

		version = NormalizeVersion(parsed);
		return true;
	}

	/// <summary>
	/// 更新のダウンロードまたは適用で発生した例外から、利用者に伝える失敗の理由を判定します。
	/// </summary>
	/// <param name="exception">発生した例外</param>
	/// <returns>失敗の理由</returns>
	internal static AppUpdateFailureReason ClassifyFailure(Exception exception) {
		const int errorDiskFull = unchecked((int)0x80070070);
		const int errorHandleDiskFull = unchecked((int)0x80070027);

		for (var current = exception; current != null; current = current.InnerException) {
			switch (current) {
				case UnauthorizedAccessException:
					return AppUpdateFailureReason.InstallLocationNotWritable;
				case IOException io when (io.HResult == errorDiskFull) || (io.HResult == errorHandleDiskFull):
					return AppUpdateFailureReason.DiskFull;
				case HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests }:
					return AppUpdateFailureReason.RateLimited;
				case HttpRequestException { StatusCode: not null }:
					return AppUpdateFailureReason.Unknown;
				case HttpRequestException:
				case HttpIOException:
				case System.Net.Sockets.SocketException:
				case TimeoutException:
					return AppUpdateFailureReason.Network;
			}
		}

		return AppUpdateFailureReason.Unknown;
	}

	/// <summary>
	/// リリースのタグが指定バージョンを表しているかどうかを判定します。
	/// </summary>
	/// <param name="release">判定するリリース情報</param>
	/// <param name="expectedVersion">期待する正規化済みバージョン</param>
	/// <returns>タグが指定バージョンを表している場合は <c>true</c></returns>
	private static bool IsReleaseOfVersion(GitHubReleaseResponse? release, Version expectedVersion) {
		return (release != null)
			&& TryParseVersion(release.TagName, out var version)
			&& (version != null)
			&& (NormalizeVersion(version) == expectedVersion);
	}

	/// <summary>
	/// 最新リリース取得APIのURL（<c>.../releases/latest</c>）から、指定タグのリリース取得APIのURL（<c>.../releases/tags/{tag}</c>）を組み立てます。
	/// </summary>
	/// <param name="latestReleaseApiUrl">最新リリース取得APIのURL</param>
	/// <param name="tagName">タグ名</param>
	/// <returns>指定タグのリリース取得APIのURL。最新リリース取得APIの形式でない場合は <c>null</c></returns>
	internal static string? BuildTagReleaseApiUrl(string latestReleaseApiUrl, string tagName) {
		const string latestSuffix = "/releases/latest";
		if (!latestReleaseApiUrl.EndsWith(latestSuffix, StringComparison.Ordinal)) {
			return null;
		}

		return $"{latestReleaseApiUrl[..^"latest".Length]}tags/{Uri.EscapeDataString(tagName)}";
	}

	/// <summary>
	/// <see cref="Version"/> の未指定フィールド（-1）を 0 に正規化します。
	/// </summary>
	/// <param name="version">正規化前のバージョン</param>
	/// <returns>4要素に正規化されたバージョン</returns>
	internal static Version NormalizeVersion(Version version) {
		var build = version.Build >= 0 ? version.Build : 0;
		var revision = version.Revision >= 0 ? version.Revision : 0;
		return new Version(version.Major, version.Minor, build, revision);
	}

	/// <summary>
	/// 表示用のバージョン文字列（例: <c>1.1.0</c>）に整形します。
	/// </summary>
	/// <param name="version">対象のバージョン</param>
	/// <returns>整形されたバージョン文字列</returns>
	public static string FormatVersion(Version version) {
		var normalized = NormalizeVersion(version);
		return normalized.Revision > 0
			? $"{normalized.Major}.{normalized.Minor}.{normalized.Build}.{normalized.Revision}"
			: $"{normalized.Major}.{normalized.Minor}.{normalized.Build}";
	}

	/// <summary>
	/// リリースURLがこのリポジトリのリリースページ（HTTPS）であるか検証し、それ以外の場合はフォールバックURLを返します。
	/// </summary>
	/// <param name="htmlUrl">検証対象のURL文字列</param>
	/// <returns>安全なリリースページURL</returns>
	internal static string ResolveSafeHtmlUrl(string? htmlUrl) {
		if (Uri.TryCreate(htmlUrl, UriKind.Absolute, out var uri)
			&& (uri.Scheme == Uri.UriSchemeHttps)
			&& IsUnderReleasesPage(uri)) {
			return uri.ToString();
		}
		return FallbackReleasesPageUrl;
	}

	/// <summary>
	/// URL がこのリポジトリのリリースページ配下かどうかを判定します。
	/// </summary>
	/// <param name="uri">判定する URL</param>
	/// <returns>リリースページ配下の場合は <c>true</c></returns>
	private static bool IsUnderReleasesPage(Uri uri) {
		var releasesPage = new Uri(FallbackReleasesPageUrl);
		return string.Equals(uri.Host, releasesPage.Host, StringComparison.OrdinalIgnoreCase)
			&& (string.Equals(uri.AbsolutePath, releasesPage.AbsolutePath, StringComparison.OrdinalIgnoreCase)
				|| uri.AbsolutePath.StartsWith(releasesPage.AbsolutePath + "/", StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// ダウンロードページまたはストアページURIが許可された安全なスキーム（HTTPS または ms-windows-store）であるか検証します。
	/// </summary>
	/// <param name="url">検証対象のURLまたはURI文字列</param>
	/// <returns>安全なURLまたはURI文字列（無効な場合はフォールバックURL）</returns>
	internal static string ResolveSafeDownloadUrl(string? url) {
		if (string.IsNullOrWhiteSpace(url)) {
			return FallbackReleasesPageUrl;
		}

		var trimmed = url.Trim();
		if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)) {
			if (uri.Scheme == Uri.UriSchemeHttps) {
				return uri.ToString();
			}
			if (string.Equals(uri.Scheme, "ms-windows-store", StringComparison.OrdinalIgnoreCase)) {
				return trimmed;
			}
		}
		return FallbackReleasesPageUrl;
	}

	/// <summary>
	/// アップデート確認用の <see cref="HttpClient"/> を生成します。
	/// </summary>
	/// <param name="currentVersion">現在のアプリケーションバージョン</param>
	/// <param name="handler">差し替え用のHTTPメッセージハンドラー（省略時はデフォルト）</param>
	/// <returns>構成済みの <see cref="HttpClient"/></returns>
	private static HttpClient CreateHttpClient(Version currentVersion, HttpMessageHandler? handler) {
		var client = handler == null
			? new HttpClient()
			: new HttpClient(handler, disposeHandler: false);
		client.Timeout = TimeSpan.FromSeconds(15);

		var versionText = FormatVersion(currentVersion);
		client.DefaultRequestHeaders.UserAgent.ParseAdd(AppLinkConstants.CreateUserAgent(versionText));
		return client;
	}

	/// <summary>
	/// テストおよび非対応環境用の <see cref="IUpdatePackageInstaller"/> ダミー実装
	/// </summary>
	private sealed class NoOpUpdatePackageInstaller : IUpdatePackageInstaller {
		/// <summary>
		/// 共有シングルトンインスタンスを取得します。
		/// </summary>
		public static NoOpUpdatePackageInstaller Instance {
			get;
		} = new();

		/// <inheritdoc />
		public bool IsAutoUpdateInstalled {
			get {
				return false;
			}
		}

		/// <inheritdoc />
		public Task<UpdatePackageInfo?> CheckForUpdatesAsync(CancellationToken cancellationToken = default) {
			return Task.FromResult<UpdatePackageInfo?>(null);
		}

		/// <inheritdoc />
		public UpdateLaunchStatus GetLaunchStatus() {
			return new UpdateLaunchStatus(null, null);
		}

		/// <inheritdoc />
		public Task<DownloadedUpdate> DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default) {
			throw new NotSupportedException();
		}

		/// <inheritdoc />
		public Task ApplyUpdatesAndRestartAsync(DownloadedUpdate downloadedUpdate, CancellationToken cancellationToken = default) {
			throw new NotSupportedException();
		}
	}
}