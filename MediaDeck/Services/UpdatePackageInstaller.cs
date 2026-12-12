using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
#if UNPACKAGED
using System.IO;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;
#else
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MediaDeck.Composition.Startup;
using MediaDeck.Views.Help;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel;
using Windows.Services.Store;
using WinRT.Interop;
#endif

namespace MediaDeck.Services;

/// <summary>
/// Velopack（Unpackaged版）または Microsoft Store（Packaged版）を使用して更新パッケージの確認・ダウンロード・適用を行うサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IUpdatePackageInstaller))]
public partial class UpdatePackageInstaller : ServiceBase, IUpdatePackageInstaller {
#if UNPACKAGED
	/// <summary>
	/// Velopack による更新確認の待ち時間の上限
	/// </summary>
	private static readonly TimeSpan VelopackCheckTimeout = TimeSpan.FromSeconds(30);

	private readonly ILogger<UpdatePackageInstaller> _logger;
	private readonly Lock _updateLock = new();
	private readonly UpdateManager? _updateManager;
	private UpdateInfo? _latestUpdateInfo;

	/// <summary>
	/// <see cref="UpdatePackageInstaller"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="logger">ロガー</param>
	public UpdatePackageInstaller(ILogger<UpdatePackageInstaller> logger) {
		this._logger = logger;
		try {
			var source = new GithubSource(AppLinkConstants.RepositoryUrl, null, false);
			this._updateManager = new UpdateManager(source);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Velopack UpdateManager の初期化に失敗しました。");
			this._updateManager = null;
		}
	}

	/// <inheritdoc />
	public bool IsAutoUpdateInstalled {
		get {
			return this._updateManager is { IsInstalled: true };
		}
	}

	/// <inheritdoc />
	public async Task<UpdatePackageInfo?> CheckForUpdatesAsync(CancellationToken cancellationToken = default) {
		if (this._updateManager is not { IsInstalled: true }) {
			return null;
		}

		var updateInfo = await CheckWithVelopackAsync(this._updateManager, cancellationToken).ConfigureAwait(false);

		lock (this._updateLock) {
			this._latestUpdateInfo = updateInfo;
		}

		if (updateInfo == null) {
			return null;
		}

		var semVer = updateInfo.TargetFullRelease.Version;
		var version = new Version(semVer.Major, semVer.Minor, semVer.Patch, 0);
		var versionText = $"{semVer.Major}.{semVer.Minor}.{semVer.Patch}";
		var notes = updateInfo.TargetFullRelease.NotesMarkdown ?? string.Empty;

		return new UpdatePackageInfo {
			Version = version,
			VersionText = versionText,
			ReleaseNotes = notes
		};
	}

	/// <inheritdoc />
	public UpdateLaunchStatus GetLaunchStatus() {
		if (Program.UpdatedToVersionText != null) {
			return new UpdateLaunchStatus(Program.UpdatedToVersionText, null);
		}

		try {
			// 更新を適用して再起動していないのに適用待ちの更新が残っている場合は、前回の更新プログラムが失敗している
			var pending = this._updateManager is { IsInstalled: true } ? this._updateManager.UpdatePendingRestart : null;
			return new UpdateLaunchStatus(null, pending?.Version.ToString());
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "適用待ちの更新の確認に失敗しました。");
			return new UpdateLaunchStatus(null, null);
		}
	}

	/// <inheritdoc />
	public async Task<DownloadedUpdate> DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default) {
		if (this._updateManager is not { IsInstalled: true }) {
			throw new InvalidOperationException("Auto-update is not installed.");
		}

		// 書き込めない場所（Program Files など）に置かれていると、アプリを終了したあとで更新プログラムが失敗するため、先に確かめる
		EnsureInstallLocationWritable();

		UpdateInfo? targetUpdate;
		lock (this._updateLock) {
			targetUpdate = this._latestUpdateInfo;
		}

		if (targetUpdate == null) {
			targetUpdate = await CheckWithVelopackAsync(this._updateManager, cancellationToken).ConfigureAwait(false);

			lock (this._updateLock) {
				this._latestUpdateInfo = targetUpdate;
			}
		}

		if (targetUpdate == null) {
			throw new InvalidOperationException("No pending update to download.");
		}

		await this._updateManager.DownloadUpdatesAsync(targetUpdate, progress, cancellationToken).ConfigureAwait(false);
		return new VelopackDownloadedUpdate(targetUpdate);
	}

	/// <inheritdoc />
	public Task ApplyUpdatesAndRestartAsync(DownloadedUpdate downloadedUpdate, CancellationToken cancellationToken = default) {
		if (this._updateManager is not { IsInstalled: true }) {
			throw new InvalidOperationException("Auto-update is not installed.");
		}

		if (downloadedUpdate is not VelopackDownloadedUpdate { UpdateInfo: var targetUpdate }) {
			throw new ArgumentException("The downloaded update was not created by this installer.", nameof(downloadedUpdate));
		}

		cancellationToken.ThrowIfCancellationRequested();

		var restartArgs = Program.StartupArguments.Length > 0 ? Program.StartupArguments : null;
		var updateManager = this._updateManager;
		void LaunchUpdater() {
			updateManager.WaitExitThenApplyUpdates(targetUpdate.TargetFullRelease, silent: false, restart: true, restartArgs: restartArgs);
		}

		if (Microsoft.UI.Xaml.Application.Current is App app) {
			// 更新プログラムは終了を 60 秒しか待たないため、終了処理を済ませてから起動してもらう
			app.ShutdownForUpdate(LaunchUpdater);
		} else {
			LaunchUpdater();
		}

		return Task.CompletedTask;
	}

	/// <summary>
	/// Velopack で更新を確認します。Velopack の確認はキャンセルトークンを受け取らないため、待ち時間の上限とキャンセルをここで掛ける。
	/// </summary>
	/// <param name="updateManager">Velopack の更新マネージャー</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新がある場合はその情報、ない場合は <c>null</c></returns>
	/// <exception cref="TimeoutException">待ち時間の上限を超えた場合</exception>
	private static Task<UpdateInfo?> CheckWithVelopackAsync(UpdateManager updateManager, CancellationToken cancellationToken) {
		return updateManager.CheckForUpdatesAsync().WaitAsync(VelopackCheckTimeout, cancellationToken);
	}

	/// <summary>
	/// アプリの配置先（Velopack のルートフォルダー）に書き込めることを確認します。
	/// </summary>
	/// <exception cref="UnauthorizedAccessException">配置先に書き込めない場合</exception>
	private static void EnsureInstallLocationWritable() {
		// Velopack は {ルート}\current にアプリを置き、更新時にルート直下でフォルダーを入れ替える
		var currentDirectory = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
		var rootDirectory = Path.GetDirectoryName(currentDirectory) ?? currentDirectory;
		var probePath = Path.Combine(rootDirectory, $".write-test-{Guid.NewGuid():N}.tmp");
		try {
			using (File.Create(probePath, 1, FileOptions.DeleteOnClose)) {
			}
		} catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) {
			throw new UnauthorizedAccessException($"The install location is not writable: {rootDirectory}", ex);
		}
	}

	/// <summary>
	/// Velopack でダウンロードした更新を表すハンドル
	/// </summary>
	/// <param name="updateInfo">ダウンロードした更新の情報</param>
	private sealed class VelopackDownloadedUpdate(UpdateInfo updateInfo) : DownloadedUpdate {
		/// <summary>
		/// ダウンロードした更新の情報を取得します。
		/// </summary>
		public UpdateInfo UpdateInfo {
			get;
		} = updateInfo;
	}
#else
	private const uint RestartNoCrash = 0x00000001;
	private const uint RestartNoHang = 0x00000002;

	private readonly IWindowService _windowService;
	private readonly WindowManager _windowManager;
	private readonly ILogger<UpdatePackageInstaller> _logger;
	private readonly Lock _updateLock = new();
	private readonly bool _isStoreSignedPackage;
	private IReadOnlyList<StorePackageUpdate>? _pendingStoreUpdates;

	[LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int RegisterApplicationRestart(string? pwzCommandLine, uint dwFlags);

	[LibraryImport("kernel32.dll")]
	private static partial int UnregisterApplicationRestart();

	[LibraryImport("user32.dll")]
	private static partial nint GetActiveWindow();

	/// <summary>
	/// <see cref="UpdatePackageInstaller"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="windowService">ウィンドウサービス</param>
	/// <param name="windowManager">ウィンドウマネージャー</param>
	/// <param name="logger">ロガー</param>
	public UpdatePackageInstaller(
		IWindowService windowService,
		WindowManager windowManager,
		ILogger<UpdatePackageInstaller> logger) {
		this._windowService = windowService;
		this._windowManager = windowManager;
		this._logger = logger;
		this._isStoreSignedPackage = CheckIsStoreSignedPackage();
	}

	/// <inheritdoc />
	public bool IsAutoUpdateInstalled {
		get {
			return this._isStoreSignedPackage;
		}
	}

	/// <inheritdoc />
	public async Task<UpdatePackageInfo?> CheckForUpdatesAsync(CancellationToken cancellationToken = default) {
		if (!this._isStoreSignedPackage) {
			return null;
		}

		cancellationToken.ThrowIfCancellationRequested();
		var storeContext = StoreContext.GetDefault();
		var updates = await storeContext.GetAppAndOptionalStorePackageUpdatesAsync().AsTask(cancellationToken).ConfigureAwait(false);
		cancellationToken.ThrowIfCancellationRequested();

		lock (this._updateLock) {
			this._pendingStoreUpdates = updates;
		}

		if ((updates == null) || (updates.Count == 0)) {
			return null;
		}

		// 表示するバージョンやリリースノートを、実際にインストールされる版に合わせるため、アプリ本体の更新パッケージの版を取り出す
		var appVersion = this.FindAppPackageVersion(updates);
		return new UpdatePackageInfo {
			Version = appVersion,
			VersionText = appVersion != null ? $"{appVersion.Major}.{appVersion.Minor}.{appVersion.Build}" : null,
			ReleaseNotes = string.Empty,
			CustomDownloadPageUrl = AppLinkConstants.MicrosoftStoreProductUri
		};
	}

	/// <summary>
	/// 更新パッケージの一覧から、このアプリ本体の更新パッケージのバージョンを取得します。
	/// </summary>
	/// <param name="updates">Store から取得した更新パッケージの一覧</param>
	/// <returns>アプリ本体の更新パッケージのバージョン。一覧に含まれない（オプションパッケージだけの更新など）場合は <c>null</c></returns>
	private Version? FindAppPackageVersion(IReadOnlyList<StorePackageUpdate> updates) {
		try {
			var familyName = Package.Current.Id.FamilyName;
			var appUpdate = updates.FirstOrDefault(u => string.Equals(u.Package.Id.FamilyName, familyName, StringComparison.OrdinalIgnoreCase));
			if (appUpdate == null) {
				return null;
			}

			var version = appUpdate.Package.Id.Version;
			return new Version(version.Major, version.Minor, version.Build, version.Revision);
		} catch (Exception ex) {
			this._logger.LogDebug(ex, "Store の更新パッケージからバージョンを取得できませんでした。");
			return null;
		}
	}

	/// <inheritdoc />
	public UpdateLaunchStatus GetLaunchStatus() {
		// Store 版の更新は OS が適用するため、アプリ側では前回の結果を扱わない
		return new UpdateLaunchStatus(null, null);
	}

	/// <inheritdoc />
	public async Task<DownloadedUpdate> DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default) {
		if (!this._isStoreSignedPackage) {
			throw new InvalidOperationException("Store auto-update is only supported for Store-signed packages.");
		}

		var storeContext = StoreContext.GetDefault();
		IReadOnlyList<StorePackageUpdate>? updates;
		lock (this._updateLock) {
			updates = this._pendingStoreUpdates;
		}

		if ((updates == null) || (updates.Count == 0)) {
			cancellationToken.ThrowIfCancellationRequested();
			updates = await storeContext.GetAppAndOptionalStorePackageUpdatesAsync().AsTask(cancellationToken).ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();

			lock (this._updateLock) {
				this._pendingStoreUpdates = updates;
			}
		}

		if ((updates == null) || (updates.Count == 0)) {
			throw new InvalidOperationException("No pending Store updates to download.");
		}

		if (storeContext.CanSilentlyDownloadStorePackageUpdates) {
			var silentOperation = storeContext.TrySilentDownloadStorePackageUpdatesAsync(updates);
			silentOperation.Progress = (_, status) => ReportStoreProgress(progress, status);
			var silentResult = await silentOperation.AsTask(cancellationToken).ConfigureAwait(false);

			if (silentResult.OverallState == StorePackageUpdateState.Completed) {
				progress?.Invoke(100);
				return new StoreDownloadedUpdate(updates);
			}

			if (silentResult.OverallState == StorePackageUpdateState.Canceled) {
				throw new OperationCanceledException("Store package update download was canceled.", cancellationToken);
			}

			this._logger.LogInformation(
				"サイレントダウンロードが完了しなかったため対話型ダウンロードへフォールバックします。State: {OverallState}",
				silentResult.OverallState);
		}

		var result = await this.RunOnUIThreadAsync(async () => {
			var hwnd = this.ResolveOwnerWindowHandle();
			if (hwnd != nint.Zero) {
				InitializeWithWindow.Initialize(storeContext, hwnd);
			}

			var operation = storeContext.RequestDownloadStorePackageUpdatesAsync(updates);
			operation.Progress = (_, status) => ReportStoreProgress(progress, status);
			return await operation.AsTask(cancellationToken);
		}).ConfigureAwait(false);

		EnsureStoreOperationCompleted(result, "download", cancellationToken);
		progress?.Invoke(100);
		return new StoreDownloadedUpdate(updates);
	}

	/// <inheritdoc />
	public async Task ApplyUpdatesAndRestartAsync(DownloadedUpdate downloadedUpdate, CancellationToken cancellationToken = default) {
		if (!this._isStoreSignedPackage) {
			throw new InvalidOperationException("Store auto-update is only supported for Store-signed packages.");
		}

		if (downloadedUpdate is not StoreDownloadedUpdate { Updates: var updates }) {
			throw new ArgumentException("The downloaded update was not created by this installer.", nameof(downloadedUpdate));
		}

		cancellationToken.ThrowIfCancellationRequested();

		if (Application.Current is App app) {
			app.SaveStateForPendingExit();
		}

		var restartCommandLine = RuntimeArgumentsParser.FormatRestartCommandLine(Program.StartupArguments);
		_ = RegisterApplicationRestart(restartCommandLine, RestartNoCrash | RestartNoHang);

		try {
			var storeContext = StoreContext.GetDefault();
			if (storeContext.CanSilentlyDownloadStorePackageUpdates) {
				var silentResult = await storeContext.TrySilentDownloadAndInstallStorePackageUpdatesAsync(updates).AsTask(cancellationToken).ConfigureAwait(false);
				if (silentResult.OverallState == StorePackageUpdateState.Completed) {
					return;
				}

				if (silentResult.OverallState == StorePackageUpdateState.Canceled) {
					throw new OperationCanceledException("Store package update install was canceled.", cancellationToken);
				}

				this._logger.LogInformation(
					"サイレントインストールが完了しなかったため対話型インストールへフォールバックします。State: {OverallState}",
					silentResult.OverallState);
			}

			var result = await this.RunOnUIThreadAsync(async () => {
				var hwnd = this.ResolveOwnerWindowHandle();
				if (hwnd != nint.Zero) {
					InitializeWithWindow.Initialize(storeContext, hwnd);
				}

				return await storeContext.RequestDownloadAndInstallStorePackageUpdatesAsync(updates).AsTask(cancellationToken);
			}).ConfigureAwait(false);

			EnsureStoreOperationCompleted(result, "install", cancellationToken);
		} finally {
			// OS がインストール中にプロセスを終了した場合はここに来ない。ここに来たのは失敗したか、終了されずに完了したときなので、
			// 以後の別の理由による終了で再起動されないよう登録を解除する
			_ = UnregisterApplicationRestart();
		}
	}

	private static bool CheckIsStoreSignedPackage() {
		try {
			return Package.Current.SignatureKind == PackageSignatureKind.Store;
		} catch {
			return false;
		}
	}

	private static void ReportStoreProgress(Action<int>? progress, StorePackageUpdateStatus status) {
		progress?.Invoke(Math.Clamp((int)Math.Round(status.TotalDownloadProgress * 100d), 0, 100));
	}

	private static void EnsureStoreOperationCompleted(StorePackageUpdateResult result, string phase, CancellationToken cancellationToken) {
		if (result.OverallState == StorePackageUpdateState.Completed) {
			return;
		}

		if (result.OverallState == StorePackageUpdateState.Canceled) {
			throw new OperationCanceledException($"Store package update {phase} was canceled.", cancellationToken);
		}

		throw new InvalidOperationException($"Store package update {phase} failed with state: {result.OverallState}");
	}

	private Window? ResolveOwnerWindow() {
		return ((Window?)this._windowService.GetOpenSubWindow<UpdateNotificationWindow>())
			?? this._windowService.GetOpenSubWindow<AboutWindow>()
			?? this._windowManager.Windows.FirstOrDefault(w => w.Window != null)?.Window;
	}

	private nint ResolveOwnerWindowHandle() {
		var window = this.ResolveOwnerWindow();
		return window != null ? WindowNative.GetWindowHandle(window) : GetActiveWindow();
	}

	private DispatcherQueue? ResolveDispatcherQueue() {
		var window = this.ResolveOwnerWindow();
		return window?.DispatcherQueue ?? (Application.Current as App)?.DispatcherQueue;
	}

	private async Task<T> RunOnUIThreadAsync<T>(Func<Task<T>> action) {
		var dispatcher = this.ResolveDispatcherQueue();
		if ((dispatcher == null) || dispatcher.HasThreadAccess) {
			return await action();
		}

		var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		if (!dispatcher.TryEnqueue(async () => {
			try {
				tcs.TrySetResult(await action());
			} catch (OperationCanceledException oce) {
				tcs.TrySetCanceled(oce.CancellationToken);
			} catch (Exception ex) {
				tcs.TrySetException(ex);
			}
		})) {
			throw new InvalidOperationException("Failed to enqueue Store update operation onto UI thread.");
		}

		return await tcs.Task.ConfigureAwait(false);
	}

	/// <summary>
	/// Microsoft Store でダウンロードした更新を表すハンドル
	/// </summary>
	/// <param name="updates">ダウンロードした更新パッケージの一覧</param>
	private sealed class StoreDownloadedUpdate(IReadOnlyList<StorePackageUpdate> updates) : DownloadedUpdate {
		/// <summary>
		/// ダウンロードした更新パッケージの一覧を取得します。
		/// </summary>
		public IReadOnlyList<StorePackageUpdate> Updates {
			get;
		} = updates;
	}
#endif
}