#if !UNPACKAGED
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Startup;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel;
using Windows.Services.Store;
using WinRT.Interop;

namespace MediaDeck.Services;

/// <summary>
/// Microsoft Store を使用して、Packaged 版の更新パッケージの確認・ダウンロード・適用を行うサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IUpdatePackageInstaller))]
public partial class StoreUpdatePackageInstaller : ServiceBase, IUpdatePackageInstaller {
	private const uint RestartNoCrash = 0x00000001;
	private const uint RestartNoHang = 0x00000002;

	private readonly WindowManager _windowManager;
	private readonly ILogger<StoreUpdatePackageInstaller> _logger;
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
	/// <see cref="StoreUpdatePackageInstaller"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="windowManager">ウィンドウマネージャー</param>
	/// <param name="logger">ロガー</param>
	public StoreUpdatePackageInstaller(
		WindowManager windowManager,
		ILogger<StoreUpdatePackageInstaller> logger) {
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

	/// <summary>
	/// Store のダイアログの親にするウィンドウのハンドルを取得します。UI スレッドで呼び出す。
	/// </summary>
	/// <returns>更新を始めた画面（このスレッドのアクティブウィンドウ）。無い場合はメインウィンドウ</returns>
	private nint ResolveOwnerWindowHandle() {
		var activeWindow = GetActiveWindow();
		if (activeWindow != nint.Zero) {
			return activeWindow;
		}

		var mainWindow = this._windowManager.Windows.FirstOrDefault(w => w.Window != null)?.Window;
		return mainWindow != null ? WindowNative.GetWindowHandle(mainWindow) : nint.Zero;
	}

	/// <summary>
	/// Store のダイアログを表示する UI スレッドのディスパッチャーを取得します。
	/// </summary>
	/// <returns>UI スレッドのディスパッチャー。取得できない場合は <c>null</c></returns>
	private static DispatcherQueue? ResolveDispatcherQueue() {
		return (Application.Current as App)?.DispatcherQueue;
	}

	private async Task<T> RunOnUIThreadAsync<T>(Func<Task<T>> action) {
		var dispatcher = ResolveDispatcherQueue();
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
}
#endif