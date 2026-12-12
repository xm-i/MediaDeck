#if UNPACKAGED
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace MediaDeck.Services;

/// <summary>
/// Velopack を使用して、Unpackaged 版（ポータブル版）の更新パッケージの確認・ダウンロード・適用を行うサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IUpdatePackageInstaller))]
public class VelopackUpdatePackageInstaller : ServiceBase, IUpdatePackageInstaller {
	/// <summary>
	/// Velopack による更新確認の待ち時間の上限
	/// </summary>
	private static readonly TimeSpan VelopackCheckTimeout = TimeSpan.FromSeconds(30);

	private readonly ILogger<VelopackUpdatePackageInstaller> _logger;
	private readonly Lock _updateLock = new();
	private readonly UpdateManager? _updateManager;
	private UpdateInfo? _latestUpdateInfo;

	/// <summary>
	/// <see cref="VelopackUpdatePackageInstaller"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="logger">ロガー</param>
	public VelopackUpdatePackageInstaller(ILogger<VelopackUpdatePackageInstaller> logger) {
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
}
#endif