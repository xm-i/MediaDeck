using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Stores.Config;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Update;

/// <summary>
/// 起動時と起動中の一定間隔で新しいバージョンを確認し、見つかったときに一度だけ利用者へ通知するサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class AppUpdateCheckScheduler : ServiceBase {
	/// <summary>
	/// 起動中に確認し直す間隔
	/// </summary>
	public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

	private readonly IAppUpdateService _appUpdateService;
	private readonly IConfigStore _configStore;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<AppUpdateCheckScheduler> _logger;
	private readonly CancellationTokenSource _cts;
	private string? _lastNotifiedVersion;

	/// <summary>
	/// <see cref="AppUpdateCheckScheduler"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appUpdateService">アプリケーション更新サービス</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="notificationService">通知サービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="logger">ロガー</param>
	public AppUpdateCheckScheduler(
		IAppUpdateService appUpdateService,
		IConfigStore configStore,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<AppUpdateCheckScheduler> logger) {
		this._appUpdateService = appUpdateService;
		this._configStore = configStore;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this._cts = new CancellationTokenSource().AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 自動確認を開始します。設定で無効にされている間は確認を行いません。
	/// </summary>
	public void Start() {
		_ = this.RunAsync(this._cts.Token);
	}

	/// <summary>
	/// 自動確認を停止し、進行中の確認をキャンセルします。
	/// </summary>
	public void Stop() {
		this._cts.Cancel();
	}

	/// <summary>
	/// 確認を 1 回行い、新しいバージョンが見つかった場合は通知します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>非同期処理を表すタスク</returns>
	internal async Task CheckOnceAsync(CancellationToken cancellationToken) {
		if (!this._configStore.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value) {
			return;
		}

		try {
			var result = await this._appUpdateService.CheckForUpdatesAsync(cancellationToken).ConfigureAwait(false);
			this.NotifyIfNewUpdate(result);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "アップデートの自動確認中に予期しないエラーが発生しました。");
		}
	}

	/// <summary>
	/// 確認結果が、まだ通知していない新しいバージョンであれば通知します。
	/// </summary>
	/// <param name="result">更新確認の結果</param>
	internal void NotifyIfNewUpdate(UpdateCheckResult result) {
		if ((result.Status != UpdateCheckStatus.UpdateAvailable) || (result.UpdateInfo is not { } updateInfo)) {
			return;
		}

		if (updateInfo.IsSkippedVersion(this._configStore.Config.EnvironmentConfig.SkippedUpdateVersion.Value)) {
			return;
		}

		var versionKey = string.IsNullOrWhiteSpace(updateInfo.VersionText) ? updateInfo.TagName : updateInfo.VersionText;
		if (string.Equals(this._lastNotifiedVersion, versionKey, StringComparison.Ordinal)) {
			return;
		}

		this._lastNotifiedVersion = versionKey;
		var message = string.IsNullOrWhiteSpace(updateInfo.VersionText)
			? this._stringProvider.GetString("UpdateAvailableNotification_Message")
			: this._stringProvider.GetString("UpdateAvailableNotification_MessageFormat", updateInfo.VersionText);
		this._notificationService.Notify(AppNotification.Info(message, this._stringProvider.GetString("UpdateAvailableNotification_Title"), autoCloseMs: 10000));
	}

	/// <summary>
	/// 起動時に 1 回、その後は <see cref="CheckInterval"/> ごとに確認します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>非同期処理を表すタスク</returns>
	private async Task RunAsync(CancellationToken cancellationToken) {
		try {
			using var timer = new PeriodicTimer(CheckInterval);
			do {
				await this.CheckOnceAsync(cancellationToken).ConfigureAwait(false);
			} while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			// 終了時のキャンセルは正常終了として扱う
		}
	}
}