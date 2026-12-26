using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.Core.Services.FileStatusUpdater;
using MediaDeck.Core.Services.MediaItemMetadataUpdater;
using MediaDeck.Core.Services.ThumbnailRegeneration;
using MediaDeck.Core.Services.Update;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Shutdown;

/// <summary>
/// アプリ終了時にバックグラウンド処理を安全な順序で停止するサービスです。
/// </summary>
/// <remarks>
/// 「監視・定期処理の停止 → ワーカーの停止と待機 → 外部プロセスの終了 → DB 書き込みの完了待ち」の順に進めます。
/// 状態ファイルの保存と DB 接続の解放は、この処理のあとで呼び出し側が行います。
/// 終わらなかった処理は破棄し、次回起動時に再開するための記録は行いません。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class GracefulShutdownService : ServiceBase {
	/// <summary>
	/// 動画の解析やサムネイル生成で起動する外部プロセスの名前
	/// </summary>
	private static readonly string[] ExternalProcessNames = ["ffprobe", "ffmpeg"];

	private readonly FileChangeMonitorService _fileChangeMonitor;
	private readonly AppUpdateCheckScheduler _updateCheckScheduler;
	private readonly FileRegistrar _fileRegistrar;
	private readonly FileStatusUpdaterService _fileStatusUpdater;
	private readonly IFileHashUpdaterService _fileHashUpdater;
	private readonly MediaItemMetadataUpdaterService _metadataUpdater;
	private readonly IThumbnailRegenerationService _thumbnailRegenerationService;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly IWebViewerService _webViewerService;
	private readonly IVideoResumePositionService _videoResumePositionService;
	private readonly IMediaViewHistoryService _mediaViewHistoryService;
	private readonly ILogger<GracefulShutdownService> _logger;
	private readonly Lock _stopLock = new();
	private Task<bool>? _stopTask;

	/// <summary>
	/// <see cref="GracefulShutdownService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="fileChangeMonitor">ファイル変更監視サービス</param>
	/// <param name="updateCheckScheduler">アップデートの自動確認</param>
	/// <param name="fileRegistrar">ファイル登録サービス</param>
	/// <param name="fileStatusUpdater">ファイル状態更新サービス</param>
	/// <param name="fileHashUpdater">ファイルハッシュ更新サービス</param>
	/// <param name="metadataUpdater">メタデータ更新サービス</param>
	/// <param name="thumbnailRegenerationService">サムネイルを作り直すサービス</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="webViewerService">LAN 内 Web ビューアのサービス</param>
	/// <param name="videoResumePositionService">動画の再生をやめた位置を覚えるサービス</param>
	/// <param name="mediaViewHistoryService">ファイルを開いた履歴を記録するサービス</param>
	/// <param name="logger">ロガー</param>
	public GracefulShutdownService(
		FileChangeMonitorService fileChangeMonitor,
		AppUpdateCheckScheduler updateCheckScheduler,
		FileRegistrar fileRegistrar,
		FileStatusUpdaterService fileStatusUpdater,
		IFileHashUpdaterService fileHashUpdater,
		MediaItemMetadataUpdaterService metadataUpdater,
		IThumbnailRegenerationService thumbnailRegenerationService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IWebViewerService webViewerService,
		IVideoResumePositionService videoResumePositionService,
		IMediaViewHistoryService mediaViewHistoryService,
		ILogger<GracefulShutdownService> logger) {
		this._fileChangeMonitor = fileChangeMonitor;
		this._updateCheckScheduler = updateCheckScheduler;
		this._fileRegistrar = fileRegistrar;
		this._fileStatusUpdater = fileStatusUpdater;
		this._fileHashUpdater = fileHashUpdater;
		this._metadataUpdater = metadataUpdater;
		this._thumbnailRegenerationService = thumbnailRegenerationService;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._webViewerService = webViewerService;
		this._videoResumePositionService = videoResumePositionService;
		this._mediaViewHistoryService = mediaViewHistoryService;
		this._logger = logger;
	}

	/// <summary>
	/// バックグラウンド処理を順に停止します。2 回目以降の呼び出しは、最初の停止処理の完了を待つだけです。
	/// </summary>
	/// <param name="workerTimeout">監視とワーカーの停止を待つ時間の上限（それぞれに適用）</param>
	/// <param name="databaseTimeout">DB 書き込みの完了を待つ時間の上限</param>
	/// <returns>すべて時間内に停止した場合は true</returns>
	public Task<bool> StopAsync(TimeSpan workerTimeout, TimeSpan databaseTimeout) {
		lock (this._stopLock) {
			return this._stopTask ??= Task.Run(() => this.StopCoreAsync(workerTimeout, databaseTimeout));
		}
	}

	/// <summary>
	/// 停止処理の本体です。
	/// </summary>
	/// <param name="workerTimeout">監視とワーカーの停止を待つ時間の上限</param>
	/// <param name="databaseTimeout">DB 書き込みの完了を待つ時間の上限</param>
	/// <returns>すべて時間内に停止した場合は true</returns>
	private async Task<bool> StopCoreAsync(TimeSpan workerTimeout, TimeSpan databaseTimeout) {
		this._logger.LogInformation("終了処理: バックグラウンド処理の停止を開始します。");

		// 監視の停止は、応答しないネットワークドライブで時間がかかることがあるため、ワーカーと並行して待つ。
		// 停止を依頼した時点で各ワーカーは投入を受け付けなくなるため、監視が遅れて止まっても新しい処理は始まらない
		var stopped = await ShutdownTargetRunner.StopAllAsync([
			new("FileChangeMonitor", () => {
				this._fileChangeMonitor.StopMonitoring();
				return Task.CompletedTask;
			}),
			new("UpdateCheckScheduler", () => {
				this._updateCheckScheduler.Stop();
				return Task.CompletedTask;
			}),
			// LAN 内 Web ビューアは DB を読むため、DB の書き込み完了を待つ前に止めて新しい要求を受け付けないようにする
			new("WebViewer", this._webViewerService.StopAsync),
			// 再生したままアプリを閉じても続きから見られるよう、DB の書き込みを締め切る前に位置を保存する
			new("VideoResumePosition", this._videoResumePositionService.FlushAsync),
			CreateWorkerTarget(this._fileStatusUpdater),
			CreateWorkerTarget(this._fileRegistrar.Worker),
			CreateWorkerTarget(this._metadataUpdater.Worker),
			CreateWorkerTarget(this._thumbnailRegenerationService.Worker),
			CreateWorkerTarget(this._fileHashUpdater.PreHashWorker),
			CreateWorkerTarget(this._fileHashUpdater.FullHashWorker),
		], workerTimeout, this._logger).ConfigureAwait(false);

		this.KillExternalProcesses();

		stopped &= await ShutdownTargetRunner.StopAllAsync(
			[new("DatabaseWrite", async () => {
				// Web ビューアが止まる直前に届いた分も残るよう、ほかの処理が止まってから閲覧履歴の保存を待ち、書き込みを締め切る
				await this._mediaViewHistoryService.FlushAsync().ConfigureAwait(false);
				await this._databaseWriteCoordinator.StopAsync().ConfigureAwait(false);
			})],
			databaseTimeout,
			this._logger).ConfigureAwait(false);

		return stopped;
	}

	/// <summary>
	/// ワーカーの停止対象を作成します。
	/// </summary>
	/// <param name="worker">ワーカー</param>
	/// <returns>停止対象</returns>
	private static ShutdownTarget CreateWorkerTarget(IBackgroundWorker worker) {
		return new(worker.Name, worker.StopAsync);
	}

	/// <summary>
	/// キャンセルしても残っている外部プロセス（画面から直接起動したサムネイル生成なども含む）を終了させます。
	/// テストから外部プロセス終了を差し替えられるよう <see langword="virtual"/> にしています。
	/// </summary>
	protected virtual void KillExternalProcesses() {
		try {
			var killed = ChildProcessUtility.KillChildren(ExternalProcessNames);
			if (killed.Count > 0) {
				this._logger.LogWarning("終了処理: 残っていた外部プロセスを終了しました。{Processes}", string.Join(", ", killed));
			}
		} catch (Exception ex) {
			this._logger.LogError(ex, "終了処理: 外部プロセスの終了中にエラーが発生しました。");
		}
	}
}