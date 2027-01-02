using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.BackgroundWorkers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// 登録済みのメディアアイテムのサムネイルを、バックグラウンドで作り直すサービスです。
/// </summary>
/// <remarks>
/// <see cref="BackgroundWorker{TItem}"/>（同時実行数 1、投入順）で 1 件ずつ処理する。
/// 処理のたびに DB から読み直すため、画面や検索結果のオブジェクトには依存しない。
/// 表示中のモデルへの反映は <see cref="FileNotifications.ThumbnailRegenerated"/> を受け取った側が行う。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton, typeof(IThumbnailRegenerationService))]
public sealed class ThumbnailRegenerationService : ServiceBase, IThumbnailRegenerationService {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly Dictionary<MediaType, IThumbnailRegenerator> _regenerators;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly CloudOnlyFilePolicy? _cloudOnlyFiles;
	private readonly ILogger _logger;
	private readonly BackgroundWorker<WorkItem> _worker;

	/// <summary>
	/// 処理中または順番待ちのまとまり。<see cref="_batchesLock"/> で保護する。
	/// </summary>
	private readonly List<ThumbnailRegenerationBatch> _activeBatches = [];
	private readonly Lock _batchesLock = new();
	private readonly ReactiveProperty<ThumbnailRegenerationBatch?> _currentBatch = new();

	/// <summary>
	/// <see cref="ThumbnailRegenerationService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DbContext ファクトリー</param>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="regenerators">メディアタイプごとのサムネイルを作り直す処理</param>
	/// <param name="notificationDispatcher">アプリ内通知ディスパッチャ</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	/// <param name="logger">ロガー（省略可）</param>
	/// <param name="priorityGate">優先度制御の関所（省略時は優先度制御なし）</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時はクラウドにしかないかどうかを確かめない）</param>
	public ThumbnailRegenerationService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IMediaItemTypeService mediaItemTypeService,
		IEnumerable<IThumbnailRegenerator> regenerators,
		AppNotificationDispatcher notificationDispatcher,
		IStringProvider stringProvider,
		ILogger<ThumbnailRegenerationService>? logger = null,
		BackgroundWorkPriorityGate? priorityGate = null,
		CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		this._dbFactory = dbFactory;
		this._mediaItemTypeService = mediaItemTypeService;
		this._regenerators = regenerators.ToDictionary(x => x.MediaType);
		this._notificationDispatcher = notificationDispatcher;
		this._stringProvider = stringProvider;
		this._cloudOnlyFiles = cloudOnlyFiles;
		this._logger = (ILogger?)logger ?? NullLogger.Instance;
		this._currentBatch.AddTo(this.CompositeDisposable);
		this._worker = new BackgroundWorker<WorkItem>(
			"ThumbnailRegeneration",
			this._logger,
			this.ProcessAsync,
			new BackgroundWorkerOptions<WorkItem> {
				MaxConcurrency = BackgroundLaneSettings.ThumbnailRegenerationConcurrency,
				Priority = BackgroundLaneSettings.ThumbnailRegenerationPriority,
				PriorityGate = priorityGate,
				OnItemFinished = this.OnItemFinished,
			}).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public IBackgroundWorker Worker {
		get {
			return this._worker;
		}
	}

	/// <inheritdoc />
	public bool HasActiveBatch {
		get {
			lock (this._batchesLock) {
				return this._activeBatches.Count > 0;
			}
		}
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<ThumbnailRegenerationBatch?> CurrentBatch {
		get {
			return this._currentBatch;
		}
	}

	/// <inheritdoc />
	public void Enqueue(ThumbnailRegenerationBatch batch) {
		ArgumentNullException.ThrowIfNull(batch);
		int accepted;
		lock (this._batchesLock) {
			this._activeBatches.Add(batch);
			this.UpdateCurrentBatch(batch);
			accepted = this._worker.EnqueueRange(batch.Items.Select(x => new WorkItem(batch, x)));
		}
		if (accepted == 0 && batch.RequestCancel()) {
			this.CompleteBatch(batch);
		}
	}

	/// <inheritdoc />
	public void Cancel(ThumbnailRegenerationBatch batch) {
		ArgumentNullException.ThrowIfNull(batch);
		if (batch.RequestCancel()) {
			this.CompleteBatch(batch);
		}
		lock (this._batchesLock) {
			// ほかのまとまりがなければ、ワーカーの件数表示も待機中に戻す。
			// ほかのまとまりがある場合、キャンセルした対象は順番が来たときに何もせず読み飛ばす
			if (this._activeBatches.TrueForAll(x => x == batch)) {
				this._worker.Cancel();
			}
		}
	}

	/// <summary>
	/// 1 件のサムネイルを作り直し、結果をまとまりに記録します。
	/// </summary>
	/// <param name="work">処理する項目。</param>
	/// <param name="workerToken">ワーカーのキャンセルトークン。</param>
	private async Task ProcessAsync(WorkItem work, CancellationToken workerToken) {
		var (batch, item) = work;
		if (!batch.TryBegin(item)) {
			return;
		}
		using var cts = CancellationTokenSource.CreateLinkedTokenSource(workerToken, batch.CancellationToken);
		ThumbnailRegenerationProgress result;
		try {
			var thumbnail = await this.RegenerateAsync(item, batch.IncludeReadErrorItems, cts.Token).ConfigureAwait(false);
			result = new ThumbnailRegenerationProgress(item, thumbnail is null ? ThumbnailRegenerationStatus.Skipped : ThumbnailRegenerationStatus.Succeeded, thumbnail?.FilePath);
		} catch (Exception ex) when (cts.IsCancellationRequested) {
			// ffmpeg などを途中で止めるとキャンセル以外の例外になることもあるため、種類によらずキャンセルとして扱う
			this._logger.LogDebug(ex, "Thumbnail regeneration was canceled. MediaItemId={MediaItemId}", item.Target.MediaItemId);
			return;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to regenerate thumbnail. MediaItemId={MediaItemId}, MediaType={MediaType}", item.Target.MediaItemId, item.Target.MediaType);
			result = new ThumbnailRegenerationProgress(item, ThumbnailRegenerationStatus.Failed, Exception: ex);
		}
		batch.Report(result);
	}

	/// <summary>
	/// DB から対象を読み込んでサムネイルを作り直し、表示中のモデルへ反映するための通知を発行します。
	/// クラウドにしかないファイルは、ダウンロードしてよい設定の場合を除いて作り直しません。
	/// </summary>
	/// <param name="item">対象。</param>
	/// <param name="includeReadErrorItems">読み込みエラー状態のアイテムも作り直すかどうか。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>作り直したサムネイルの情報。作り直さなかった場合は <see langword="null"/>。</returns>
	private async Task<MediaItemThumbnail?> RegenerateAsync(ThumbnailRegenerationItem item, bool includeReadErrorItems, CancellationToken cancellationToken) {
		if (!this._regenerators.TryGetValue(item.Target.MediaType, out var regenerator)) {
			return null;
		}
		using var model = await this.LoadModelAsync(item.Target.MediaItemId, cancellationToken).ConfigureAwait(false);
		if (model is null || (model.HealthStatus == FileHealthStatus.ReadError && !includeReadErrorItems)) {
			return null;
		}
		if (this._cloudOnlyFiles is { } cloudOnlyFiles) {
			if (!cloudOnlyFiles.CanReadInBackground(model.FilePath)) {
				return null;
			}
			await cloudOnlyFiles.DownloadIfCloudOnlyAsync(model.FilePath, cancellationToken).ConfigureAwait(false);
		}
		if (!await regenerator.RegenerateAsync(model, item.Settings, cancellationToken).ConfigureAwait(false)) {
			return null;
		}
		var thumbnail = MediaItemThumbnail.FromModel(model);
		FileNotifications.ThumbnailRegenerated.OnNext(thumbnail);
		return thumbnail;
	}

	/// <summary>
	/// 対象のモデルを DB から作ります。表示中のモデルとは別のものです。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>モデル。順番待ちの間に削除されていた場合は <see langword="null"/>。</returns>
	private async Task<IMediaItemModel?> LoadModelAsync(long mediaItemId, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var record = await this._mediaItemTypeService
			.IncludeTables(db.MediaItems.AsNoTracking().Include(x => x.MediaItemTags))
			.FirstOrDefaultAsync(x => x.MediaItemId == mediaItemId, cancellationToken)
			.ConfigureAwait(false);
		return record is null ? null : this._mediaItemTypeService.CreateMediaItemModelFromRecord(record);
	}

	/// <summary>
	/// 項目がワーカーから離れたときの後始末です。
	/// </summary>
	/// <param name="work">ワーカーから離れた項目。</param>
	private void OnItemFinished(WorkItem work) {
		if (work.Batch.Leave(work.Item)) {
			this.CompleteBatch(work.Batch);
		}
	}

	/// <summary>
	/// 終わったまとまりを一覧から外し、結果を知らせます。次のまとまりがなければ、結果を画面で開き直せるよう 1 つだけ残します。
	/// </summary>
	/// <param name="batch">終わったまとまり。</param>
	private void CompleteBatch(ThumbnailRegenerationBatch batch) {
		lock (this._batchesLock) {
			this._activeBatches.Remove(batch);
			this.UpdateCurrentBatch(batch);
		}
		if (!batch.IsCanceled) {
			this.NotifyResult(batch);
		}
		batch.Complete();
	}

	/// <summary>
	/// 進み具合の画面で開くまとまりを更新します。<see cref="_batchesLock"/> の中で呼び出します。
	/// </summary>
	/// <param name="latest">処理中や順番待ちのまとまりがない場合に残すまとまり。</param>
	private void UpdateCurrentBatch(ThumbnailRegenerationBatch latest) {
		// アプリの終了でこのサービスを破棄したあとに、処理中だった 1 件が終わることがある
		if (!this._currentBatch.IsCompletedOrDisposed) {
			this._currentBatch.Value = this._activeBatches.Count > 0 ? this._activeBatches[0] : latest;
		}
	}

	/// <summary>
	/// 終わったまとまりの件数をアプリ内通知で知らせます。
	/// </summary>
	/// <param name="batch">終わったまとまり。</param>
	private void NotifyResult(ThumbnailRegenerationBatch batch) {
		var message = this._stringProvider.GetString("BulkThumbnailRegeneration_Notify_ResultFormat", batch.SucceededCount, batch.SkippedCount, batch.FailedCount);
		this._notificationDispatcher.Notify.OnNext(batch.FailedCount > 0
			? AppNotification.Warning(message, this._stringProvider.GetString("BulkThumbnailRegeneration_Notify_CompletedWithErrorsTitle"))
			: AppNotification.Success(message, this._stringProvider.GetString("BulkThumbnailRegeneration_Notify_CompletedTitle")));
	}

	/// <summary>
	/// ワーカーに投入する項目です。
	/// </summary>
	/// <param name="Batch">項目の属するまとまり。</param>
	/// <param name="Item">対象。</param>
	private readonly record struct WorkItem(ThumbnailRegenerationBatch Batch, ThumbnailRegenerationItem Item);
}