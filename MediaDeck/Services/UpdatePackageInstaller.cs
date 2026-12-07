using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
#if UNPACKAGED
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;
#endif

namespace MediaDeck.Services;

/// <summary>
/// Velopack を使用して更新パッケージの確認・ダウンロード・適用を行うサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IUpdatePackageInstaller))]
public class UpdatePackageInstaller : ServiceBase, IUpdatePackageInstaller {
#if UNPACKAGED
	private const string RepositoryUrl = "https://github.com/xm-i/MediaDeck";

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
			var source = new GithubSource(RepositoryUrl, null, false);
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

		cancellationToken.ThrowIfCancellationRequested();
		var updateInfo = await this._updateManager.CheckForUpdatesAsync().ConfigureAwait(false);
		cancellationToken.ThrowIfCancellationRequested();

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
	public async Task DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default) {
		if (this._updateManager is not { IsInstalled: true }) {
			throw new InvalidOperationException("Auto-update is not installed.");
		}

		UpdateInfo? targetUpdate;
		lock (this._updateLock) {
			targetUpdate = this._latestUpdateInfo;
		}

		if (targetUpdate == null) {
			cancellationToken.ThrowIfCancellationRequested();
			targetUpdate = await this._updateManager.CheckForUpdatesAsync().ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();

			lock (this._updateLock) {
				this._latestUpdateInfo = targetUpdate;
			}
		}

		if (targetUpdate == null) {
			throw new InvalidOperationException("No pending update to download.");
		}

		await this._updateManager.DownloadUpdatesAsync(targetUpdate, progress, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public void ApplyUpdatesAndRestart() {
		if (this._updateManager is not { IsInstalled: true }) {
			throw new InvalidOperationException("Auto-update is not installed.");
		}

		UpdateInfo? targetUpdate;
		lock (this._updateLock) {
			targetUpdate = this._latestUpdateInfo;
		}

		if (targetUpdate == null) {
			throw new InvalidOperationException("No pending update to apply.");
		}

		var restartArgs = Program.StartupArguments.Length > 0 ? Program.StartupArguments : null;
		this._updateManager.WaitExitThenApplyUpdates(targetUpdate.TargetFullRelease, silent: false, restart: true, restartArgs: restartArgs);

		if (Microsoft.UI.Xaml.Application.Current is App app) {
			app.ShutdownForUpdate();
		}
	}
#else
	/// <summary>
	/// <see cref="UpdatePackageInstaller"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UpdatePackageInstaller() {
	}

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
	public Task DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default) {
		throw new NotSupportedException("Auto-update via Velopack is not supported in packaged builds.");
	}

	/// <inheritdoc />
	public void ApplyUpdatesAndRestart() {
		throw new NotSupportedException("Auto-update via Velopack is not supported in packaged builds.");
	}
#endif
}