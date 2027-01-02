using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.FileChangeMonitor;

/// <summary>
/// 未処理のファイル変更リストの管理およびDBとファイルシステム実態の差分計算（Reconcile）のスケジューリングを担うクラスです。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class FileChangeTracker : ServiceBase {
	private const int MaxFileReadRetryCount = 5;
	private const int MaxDbGenerationRetryCount = 3;

	/// <summary>
	/// 未処理の変更を 1 件ずつではなく、残すものを入れ直す形でまとめて除く件数。
	/// </summary>
	private const int BulkRemoveThreshold = 100;

	/// <summary>
	/// 想定外の例外で差分計算に失敗した場合の再試行待機時間の上限です。
	/// </summary>
	private static readonly TimeSpan MaxFailureRetryDelay = TimeSpan.FromMinutes(1);

	private readonly ILogger<FileChangeTracker> _logger;
	private readonly ConfigModel _config;
	private readonly FileChangeReconciler _reconciler;
	private readonly Lock _lock = new();
	private readonly SemaphoreSlim _processLock = new(1, 1);
	private readonly CancellationTokenSource _disposeCts = new();

	private readonly HashSet<string> _dirtyPaths = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _changedCandidatePaths = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<RenameOperation> _renameHistory = [];
	/// <summary><see cref="UnprocessedChanges"/> のうち、追加されたファイルのパス。</summary>
	private readonly HashSet<string> _pendingAddedPaths = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, DateTime> _lastWriteTimes = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, int> _retryCounts = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<(long Generation, FileChangeItem Item)> _removedDuringReconcile = [];
	private readonly HashSet<string> _dbUpdatedPathsDuringReconcile = new(StringComparer.OrdinalIgnoreCase);
	private readonly Subject<IReadOnlyList<(long MediaItemId, string FilePath)>> _reanalyzeRequested = new();
	private readonly Subject<IReadOnlyList<CloudOnlyChange>> _cloudOnlyChanged = new();
	private CancellationTokenSource? _debounceCts;
	private long _reconcileGeneration;
	private long _dbMutationGeneration;
	private bool _isReconciling;
	private bool _isDisposed;
	private int _consecutiveFailureCount;

	/// <summary>
	/// 未処理の変更リスト（差分確定済みのアイテムのみ保持）
	/// </summary>
	public ObservableList<FileChangeItem> UnprocessedChanges {
		get;
	} = new();

	/// <summary>
	/// エラー状態のファイルの更新や、未読み込みのファイルのダウンロードを検知して、再解析が必要になった対象一覧の通知ストリーム
	/// </summary>
	public Observable<IReadOnlyList<(long MediaItemId, string FilePath)>> ReanalyzeRequested {
		get {
			return this._reanalyzeRequested;
		}
	}

	/// <summary>
	/// 中身がクラウドにしかないかどうかが変わった、登録済みのファイルの一覧の通知ストリーム
	/// </summary>
	public Observable<IReadOnlyList<CloudOnlyChange>> CloudOnlyChanged {
		get {
			return this._cloudOnlyChanged;
		}
	}

	/// <summary>
	/// 連続したファイル変更や書き込みの安定を待つデバウンス時間
	/// </summary>
	public TimeSpan StabilityDelay {
		get;
		set;
	} = TimeSpan.FromMilliseconds(500);

	/// <summary>
	/// ドライブや共有フォルダのルートに届くかどうかを確かめる処理を設定します（テストで差し替えるため）。
	/// </summary>
	internal Func<string, bool> RootExists {
		set {
			this._reconciler.RootExists = value;
		}
	}

	/// <summary>
	/// <see cref="FileChangeTracker"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DBコンテキストファクトリー</param>
	/// <param name="logger">ロガー</param>
	/// <param name="config">設定モデル</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時は設定から作る）</param>
	public FileChangeTracker(IDbContextFactory<MediaDeckDbContext> dbFactory, ILogger<FileChangeTracker> logger, ConfigModel config, CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		this._logger = logger;
		this._config = config;
		this._reanalyzeRequested.AddTo(this.CompositeDisposable);
		this._cloudOnlyChanged.AddTo(this.CompositeDisposable);
		this._reconciler = new FileChangeReconciler(
			dbFactory,
			config,
			logger,
			this.TryConsumeRetrySlot,
			this.ResetRetryCount,
			cloudOnlyFiles ?? new CloudOnlyFilePolicy(config));
	}

	/// <summary>
	/// ファイル・フォルダ作成イベントを通知します。
	/// </summary>
	/// <param name="path">作成されたファイルまたはフォルダのパス</param>
	public void OnCreated(string path) {
		var normPath = FileChangePathUtility.NormalizePath(path);
		if (string.IsNullOrEmpty(normPath)) {
			return;
		}

		this._logger.LogDebug("File created (Dirty): {Path}", normPath);
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			this._dirtyPaths.Add(normPath);
			this._lastWriteTimes[normPath] = DateTime.UtcNow;
			this._retryCounts.Remove(normPath);
		}
		this.ScheduleReconcile();
	}

	/// <summary>
	/// ファイル・フォルダ削除イベントを通知します。
	/// </summary>
	/// <param name="path">削除されたファイルまたはフォルダのパス</param>
	public void OnDeleted(string path) {
		var normPath = FileChangePathUtility.NormalizePath(path);
		if (string.IsNullOrEmpty(normPath)) {
			return;
		}

		this._logger.LogDebug("File deleted (Dirty): {Path}", normPath);
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			this._dirtyPaths.Add(normPath);
			this._lastWriteTimes.Remove(normPath);
			this._retryCounts.Remove(normPath);
		}
		this.ScheduleReconcile();
	}

	/// <summary>
	/// ファイル・フォルダ名変更（同一ドライブ内移動）イベントを通知します。
	/// </summary>
	/// <param name="oldPath">変更前のパス</param>
	/// <param name="newPath">変更後のパス</param>
	public void OnRenamed(string oldPath, string newPath) {
		var normOld = FileChangePathUtility.NormalizePath(oldPath);
		var normNew = FileChangePathUtility.NormalizePath(newPath);
		if (string.IsNullOrEmpty(normOld) || string.IsNullOrEmpty(normNew)) {
			return;
		}

		this._logger.LogDebug("File renamed (Dirty): {OldPath} -> {NewPath}", normOld, normNew);
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			this._dirtyPaths.Add(normOld);
			this._dirtyPaths.Add(normNew);
			if (this._lastWriteTimes.Remove(normOld, out var writeTime)) {
				this._lastWriteTimes[normNew] = writeTime;
			} else {
				this._lastWriteTimes[normNew] = DateTime.UtcNow;
			}
			this._retryCounts.Remove(normOld);
			this._retryCounts.Remove(normNew);

			if (!string.Equals(normOld, normNew, StringComparison.Ordinal)) {
				if (this._renameHistory.Count == 0
					|| !string.Equals(this._renameHistory[^1].OldPath, normOld, StringComparison.Ordinal)
					|| !string.Equals(this._renameHistory[^1].NewPath, normNew, StringComparison.Ordinal)) {
					this._renameHistory.Add(new RenameOperation(normOld, normNew));
				}
			}
		}
		this.ScheduleReconcile();
	}

	/// <summary>
	/// ファイル変更イベントを通知します。
	/// </summary>
	/// <param name="path">変更されたファイルのパス</param>
	public void OnChanged(string path) {
		var normPath = FileChangePathUtility.NormalizePath(path);
		if (string.IsNullOrEmpty(normPath)) {
			return;
		}

		this._logger.LogDebug("File changed (Dirty): {Path}", normPath);
		bool shouldSchedule;
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			// 登録待ちの追加ファイルは、コピーの途中に計算したハッシュ（または使用中で計算できなかったもの）を持っていることがある。
			// そのままでは移動元の削除と結び付かず「削除」と「追加」になるため、書き込まれたら計算し直す
			if (this._pendingAddedPaths.Contains(normPath)) {
				this._dirtyPaths.Add(normPath);
			}
			shouldSchedule = FileChangePathUtility.IsSelfOrDescendantOfAny(normPath, this._dirtyPaths);
			if (shouldSchedule) {
				this._lastWriteTimes[normPath] = DateTime.UtcNow;
			} else if (this.IsTargetFileExtension(normPath)) {
				this._changedCandidatePaths.Add(normPath);
				this._lastWriteTimes[normPath] = DateTime.UtcNow;
				shouldSchedule = true;
			}
		}

		if (shouldSchedule) {
			this.ScheduleReconcile();
		}
	}

	/// <summary>
	/// 指定されたファイルパスが監視対象のメディア拡張子に一致するかどうかを判定します。
	/// </summary>
	private bool IsTargetFileExtension(string filePath) {
		var ext = Path.GetExtension(filePath);
		if (string.IsNullOrWhiteSpace(ext)) {
			return false;
		}
		foreach (var target in this._config.ScanConfig.TargetExtensions) {
			var mediaType = target.MediaType.Value;
			if (mediaType is not (MediaType.Unknown or MediaType.FolderGroup)
				&& string.Equals(target.Extension.Value, ext, StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// 蓄積された変更トリガーについて、DBの状態とディスク上の実態を比較して未処理変更リストを更新します。
	/// </summary>
	public async Task ProcessPendingChangesAsync() {
		await this.ProcessPendingChangesCoreAsync(respectStabilityDelay: false).ConfigureAwait(false);
	}

	/// <summary>
	/// 指定されたアイテムをリストから一括削除します（無視操作など、DB変更を伴わない除外用）。
	/// </summary>
	/// <param name="items">削除対象のアイテム一覧</param>
	public void RemoveItems(IEnumerable<FileChangeItem> items) {
		var itemList = items.ToList();
		if (itemList.Count == 0) {
			return;
		}

		lock (this._lock) {
			var targetKeys = itemList.Select(ChangeItemKey.Create).ToHashSet();
			var targetElements = this.UnprocessedChanges
				.Where(x => targetKeys.Contains(ChangeItemKey.Create(x)))
				.ToList();
			this.RemoveUnprocessedChangesLocked(targetElements);
			if (this._isReconciling) {
				foreach (var item in itemList) {
					this._removedDuringReconcile.Add((this._reconcileGeneration, item));
				}
			}
		}
	}

	/// <summary>
	/// DBへ反映済みの変更アイテムをリストから削除し、反映中に別パスへ再変更されていた同一IDアイテムの基準パスを更新します。
	/// </summary>
	/// <param name="appliedItems">DBおよび登録キューへ反映した変更アイテム一覧</param>
	/// <param name="updatedPathsById">DB上で新しいパスへ更新されたメディアアイテムIDと更新後パスの対応</param>
	/// <param name="deletedIds">DBから削除されたメディアアイテムIDの集合</param>
	public void NotifyChangesApplied(
		IEnumerable<FileChangeItem> appliedItems,
		IReadOnlyDictionary<long, string> updatedPathsById,
		IReadOnlyCollection<long> deletedIds) {
		var itemList = appliedItems.ToList();
		var deletedIdSet = deletedIds as ISet<long> ?? deletedIds.ToHashSet();
		var needsReschedule = false;

		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}

			this.RecordAppliedMutationsLocked(itemList, updatedPathsById, deletedIdSet);
			needsReschedule = this.UpdateUnprocessedChangesOnApplyLocked(itemList, deletedIdSet, updatedPathsById);
		}

		if (needsReschedule) {
			this.ScheduleReconcile();
		}
	}

	/// <summary>
	/// 反映済みの変更およびDB更新パスを進行中の差分計算世代向けに記録します。
	/// </summary>
	/// <param name="itemList">反映した変更アイテム一覧</param>
	/// <param name="updatedPathsById">DB上でパス更新されたアイテムの対応表</param>
	/// <param name="deletedIdSet">DBから削除されたメディアアイテムID集合</param>
	private void RecordAppliedMutationsLocked(
		List<FileChangeItem> itemList,
		IReadOnlyDictionary<long, string> updatedPathsById,
		ISet<long> deletedIdSet) {
		if (updatedPathsById.Count > 0 || deletedIdSet.Count > 0) {
			this._dbMutationGeneration++;
		}

		if (!this._isReconciling) {
			return;
		}

		foreach (var item in itemList) {
			this._removedDuringReconcile.Add((this._reconcileGeneration, item));
			if (!string.IsNullOrEmpty(item.OldPath)) {
				this._dbUpdatedPathsDuringReconcile.Add(FileChangePathUtility.NormalizePath(item.OldPath));
			}
			if (!string.IsNullOrEmpty(item.NewPath)) {
				this._dbUpdatedPathsDuringReconcile.Add(FileChangePathUtility.NormalizePath(item.NewPath));
			}
		}
		foreach (var updatedPath in updatedPathsById.Values) {
			var normUpdated = FileChangePathUtility.NormalizePath(updatedPath);
			if (!string.IsNullOrEmpty(normUpdated)) {
				this._dbUpdatedPathsDuringReconcile.Add(normUpdated);
			}
		}
	}

	/// <summary>
	/// 反映結果に応じて <see cref="UnprocessedChanges"/> を更新し、再評価が必要かを返します。
	/// </summary>
	/// <param name="itemList">反映した変更アイテム一覧</param>
	/// <param name="deletedIdSet">削除されたメディアアイテムID集合</param>
	/// <param name="updatedPathsById">DB上でパス更新されたアイテムの対応表</param>
	/// <returns>再評価のスケジュールが必要な場合は true</returns>
	private bool UpdateUnprocessedChangesOnApplyLocked(
		List<FileChangeItem> itemList,
		ISet<long> deletedIdSet,
		IReadOnlyDictionary<long, string> updatedPathsById) {
		var needsReschedule = false;
		var toRemove = new List<FileChangeItem>();
		var toAdd = new List<FileChangeItem>();
		var handledMutatedIds = new HashSet<long>();
		var appliedKeys = itemList.Select(ChangeItemKey.Create).ToHashSet();

		foreach (var existing in this.UnprocessedChanges) {
			if (appliedKeys.Contains(ChangeItemKey.Create(existing))) {
				toRemove.Add(existing);
				if (existing.MediaItemId.HasValue) {
					handledMutatedIds.Add(existing.MediaItemId.Value);
				}
				continue;
			}
			if (!existing.MediaItemId.HasValue) {
				continue;
			}

			var id = existing.MediaItemId.Value;
			if (deletedIdSet.Contains(id)) {
				handledMutatedIds.Add(id);
				// DBレコードが既に削除された後に別操作へ変わっていた場合は、最新パスで再評価する
				toRemove.Add(existing);
				if (!string.IsNullOrEmpty(existing.NewPath)) {
					this._dirtyPaths.Add(FileChangePathUtility.NormalizePath(existing.NewPath));
					needsReschedule = true;
				}
				continue;
			}

			if (!updatedPathsById.TryGetValue(id, out var newDbPath)) {
				continue;
			}

			handledMutatedIds.Add(id);

			// 反映中に B -> C 等へ再変更されていた場合は、基準パス(OldPath)を最新のDBパス(B)へ合わせる
			var normNewDbPath = FileChangePathUtility.NormalizePath(newDbPath);
			var normExistingOldPath = FileChangePathUtility.NormalizePath(existing.OldPath);
			if (string.Equals(normExistingOldPath, normNewDbPath, StringComparison.Ordinal)) {
				continue;
			}

			toRemove.Add(existing);
			var normExistingNewPath = FileChangePathUtility.NormalizePath(existing.NewPath);
			if (existing.ChangeType is FileChangeType.Renamed or FileChangeType.Moved
				&& string.Equals(normNewDbPath, normExistingNewPath, StringComparison.Ordinal)) {
				// DBの更新後パスと一致したため差分なし
				continue;
			}
			toAdd.Add(CreateRebasedItem(existing, newDbPath));
		}

		this.RemoveUnprocessedChangesLocked(toRemove);
		this.AddUnprocessedChangesLocked(toAdd);

		if (this.QueueUnmatchedAppliedMutationsLocked(itemList, deletedIdSet, updatedPathsById, handledMutatedIds)) {
			needsReschedule = true;
		}

		return needsReschedule;
	}

	/// <summary>
	/// DB が更新・削除されたにもかかわらず <see cref="UnprocessedChanges"/> 上に該当IDが存在しなかった変更
	/// （適用中に別イベントで相殺消去されていたケース等）のパスを再評価対象へ積みます。
	/// </summary>
	/// <param name="itemList">反映した変更アイテム一覧</param>
	/// <param name="deletedIdSet">削除されたメディアアイテムID集合</param>
	/// <param name="updatedPathsById">DB上でパス更新されたアイテムの対応表</param>
	/// <param name="handledMutatedIds">既にリスト上で対応処理済みのメディアアイテムID集合</param>
	/// <returns>再評価対象パスを 1 件以上積んだ場合は true</returns>
	private bool QueueUnmatchedAppliedMutationsLocked(
		List<FileChangeItem> itemList,
		ISet<long> deletedIdSet,
		IReadOnlyDictionary<long, string> updatedPathsById,
		HashSet<long> handledMutatedIds) {
		var queued = false;
		foreach (var item in itemList) {
			if (!item.MediaItemId.HasValue) {
				continue;
			}
			var id = item.MediaItemId.Value;
			var isMutated = updatedPathsById.ContainsKey(id) || deletedIdSet.Contains(id);
			if (!isMutated || !handledMutatedIds.Add(id)) {
				continue;
			}

			if (!string.IsNullOrEmpty(item.OldPath)) {
				this._dirtyPaths.Add(FileChangePathUtility.NormalizePath(item.OldPath));
				queued = true;
			}
			if (!string.IsNullOrEmpty(item.NewPath)) {
				this._dirtyPaths.Add(FileChangePathUtility.NormalizePath(item.NewPath));
				queued = true;
			}
			if (updatedPathsById.TryGetValue(id, out var updatedPath) && !string.IsNullOrEmpty(updatedPath)) {
				this._dirtyPaths.Add(FileChangePathUtility.NormalizePath(updatedPath));
				queued = true;
			}
		}
		return queued;
	}

	/// <summary>
	/// 基準パスを最新の DB パスへ差し替えた <see cref="FileChangeItem"/> を生成します。
	/// </summary>
	/// <param name="existing">元の変更アイテム</param>
	/// <param name="newDbPath">更新後の DB パス</param>
	/// <returns>生成された変更アイテム</returns>
	private static FileChangeItem CreateRebasedItem(FileChangeItem existing, string newDbPath) {
		return new FileChangeItem {
			MediaItemId = existing.MediaItemId,
			ChangeType = existing.ChangeType,
			OldPath = newDbPath,
			NewPath = existing.NewPath,
			FileSize = existing.FileSize,
			ModifiedTime = existing.ModifiedTime,
			IsMatchedWithoutHash = existing.IsMatchedWithoutHash,
			OldHash = existing.OldHash,
			NewHash = existing.NewHash,
			IsPending = false
		};
	}

	/// <summary>
	/// デバウンス後に差分計算処理を実行するようスケジュールします。
	/// </summary>
	private void ScheduleReconcile() {
		TimeSpan delay;
		CancellationToken token;
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			delay = this.StabilityDelay;
			token = this.ResetDebounceTokenLocked();
		}
		this.LaunchDebouncedReconcile(delay, token);
	}

	/// <summary>
	/// 既存のデバウンストークンをキャンセル・破棄し、新しいトークンを発行します。
	/// </summary>
	/// <returns>新しく発行されたキャンセルトークン</returns>
	private CancellationToken ResetDebounceTokenLocked() {
		this._debounceCts?.Cancel();
		this._debounceCts?.Dispose();
		this._debounceCts = new CancellationTokenSource();
		return this._debounceCts.Token;
	}

	/// <summary>
	/// 指定された遅延時間の後に差分計算を実行する非同期タスクを起動します。
	/// </summary>
	/// <param name="delay">待機するデバウンス時間</param>
	/// <param name="token">キャンセルトークン</param>
	private void LaunchDebouncedReconcile(TimeSpan delay, CancellationToken token) {
		if (delay > TimeSpan.Zero) {
			_ = this.RunDebouncedReconcileAsync(delay, token);
		} else {
			_ = Task.Run(() => this.RunDebouncedReconcileAsync(delay, token), token);
		}
	}

	/// <summary>
	/// デバウンス待機後に未処理の変更を差分計算します。
	/// </summary>
	/// <param name="delay">待機するデバウンス時間</param>
	/// <param name="token">キャンセルトークン</param>
	private async Task RunDebouncedReconcileAsync(TimeSpan delay, CancellationToken token) {
		try {
			if (delay > TimeSpan.Zero) {
				await Task.Delay(delay, token).ConfigureAwait(false);
			}
			if (!token.IsCancellationRequested) {
				await this.ProcessPendingChangesCoreAsync(respectStabilityDelay: true).ConfigureAwait(false);
			}
		} catch (OperationCanceledException) {
			// 新しい変更イベントによりデバウンスタイマーが更新された場合は無視
		} catch (ObjectDisposedException) {
			// 破棄処理とのタイミング競合は無視
		} catch (Exception ex) {
			this._logger.LogError(ex, "Error while reconciling file changes");
		}
	}

	/// <summary>
	/// 蓄積された未処理トリガーのスナップショットを取得し、リトライ込みで差分計算を実行・反映します。
	/// </summary>
	/// <param name="respectStabilityDelay">最終書き込み時刻からの安定待機時間を考慮するかどうか</param>
	private async Task ProcessPendingChangesCoreAsync(bool respectStabilityDelay) {
		var disposeToken = this.GetDisposeTokenIfAlive();
		if (disposeToken is not { } token) {
			return;
		}

		try {
			await this._processLock.WaitAsync(token).ConfigureAwait(false);
		} catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) {
			return;
		}

		long currentReconcileGeneration = 0;
		var enteredReconciling = false;

		try {
			if (!this.TryPrepareReconcileBatch(
				respectStabilityDelay,
				out var batch,
				out var rescheduleDelay,
				out var rescheduleToken) || batch is null) {
				if (rescheduleDelay.HasValue) {
					this.LaunchDebouncedReconcile(rescheduleDelay.Value, rescheduleToken);
				}
				return;
			}

			currentReconcileGeneration = batch.ReconcileGeneration;
			enteredReconciling = true;

			bool committed;
			try {
				committed = await this.ExecuteReconcileWithRetriesAsync(batch, token).ConfigureAwait(false);
			} catch (Exception ex) when (!IsDisposeCancellation(ex, token)) {
				// 想定外の例外（DB エラー等）でも切り出したトリガーを失わないよう、未処理キューへ戻して間隔を空けて再試行する
				var retryDelay = this.NextFailureRetryDelay();
				this._logger.LogError(ex, "Unexpected error while reconciling file changes. Restoring {Count} dirty paths and retrying in {Delay}", batch.DirtyPaths.Count, retryDelay);
				this.RestoreFailedBatch(batch.DirtyPaths, batch.ChangedCandidatePaths, batch.RenameHistory, retryDelay);
				return;
			}

			Interlocked.Exchange(ref this._consecutiveFailureCount, 0);
			if (!committed) {
				this.RestoreFailedBatch(batch.DirtyPaths, batch.ChangedCandidatePaths, batch.RenameHistory);
			}
		} catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) {
			// Dispose 時のキャンセルは無視
		} finally {
			if (enteredReconciling) {
				lock (this._lock) {
					this._isReconciling = false;
					this._removedDuringReconcile.RemoveAll(x => x.Generation <= currentReconcileGeneration);
					this._dbUpdatedPathsDuringReconcile.Clear();
				}
			}
			try {
				this._processLock.Release();
			} catch (ObjectDisposedException) {
				// Dispose との競合は無視
			}
		}
	}

	/// <summary>
	/// 例外が破棄に伴うキャンセルによるものかどうかを判定します。
	/// </summary>
	/// <param name="ex">判定する例外</param>
	/// <param name="disposeToken">破棄連動キャンセルトークン</param>
	/// <returns>破棄に伴うキャンセルの場合は true</returns>
	private static bool IsDisposeCancellation(Exception ex, CancellationToken disposeToken) {
		return ex is ObjectDisposedException
			|| (ex is OperationCanceledException && disposeToken.IsCancellationRequested);
	}

	/// <summary>
	/// 想定外の例外が連続した回数に応じて、次の再試行までの待機時間を指数的に延ばして返します。
	/// 失敗し続ける場合でもログや DB アクセスが短時間に集中しないようにするためのものです。
	/// </summary>
	/// <returns>次の再試行までの待機時間</returns>
	private TimeSpan NextFailureRetryDelay() {
		var failureCount = Interlocked.Increment(ref this._consecutiveFailureCount);
		var baseDelay = this.StabilityDelay > TimeSpan.Zero ? this.StabilityDelay : TimeSpan.FromMilliseconds(200);
		var multiplier = Math.Pow(2, Math.Min(failureCount - 1, 10));
		var delay = TimeSpan.FromMilliseconds(baseDelay.TotalMilliseconds * multiplier);
		return delay < MaxFailureRetryDelay ? delay : MaxFailureRetryDelay;
	}

	/// <summary>
	/// インスタンスが破棄されていない場合に破棄連動キャンセルトークンを取得します。
	/// </summary>
	/// <returns>破棄されていない場合はキャンセルトークン、破棄済みの場合は null</returns>
	private CancellationToken? GetDisposeTokenIfAlive() {
		lock (this._lock) {
			return this._isDisposed ? null : this._disposeCts.Token;
		}
	}

	/// <summary>
	/// 蓄積された変更トリガーから今回の差分計算バッチを切り出します。安定待機が必要な場合は再スケジュール情報を返します。
	/// </summary>
	/// <param name="respectStabilityDelay">安定待機時間を考慮するかどうか</param>
	/// <param name="batch">切り出された差分計算バッチ</param>
	/// <param name="rescheduleDelay">再スケジュールが必要な場合の遅延時間</param>
	/// <param name="rescheduleToken">再スケジュール用のキャンセルトークン</param>
	/// <returns>差分計算を実行できる場合は true</returns>
	private bool TryPrepareReconcileBatch(
		bool respectStabilityDelay,
		out ReconcileBatch? batch,
		out TimeSpan? rescheduleDelay,
		out CancellationToken rescheduleToken) {
		batch = null;
		rescheduleDelay = null;
		rescheduleToken = default;

		lock (this._lock) {
			if (this._isDisposed || (this._dirtyPaths.Count == 0 && this._changedCandidatePaths.Count == 0)) {
				return false;
			}

			if (respectStabilityDelay && this.StabilityDelay > TimeSpan.Zero) {
				var remaining = this.CalculateRemainingStabilityDelayLocked();
				if (remaining > TimeSpan.Zero) {
					rescheduleDelay = remaining + TimeSpan.FromMilliseconds(15);
					rescheduleToken = this.ResetDebounceTokenLocked();
					return false;
				}
			}

			var dirtyPaths = new HashSet<string>(this._dirtyPaths, StringComparer.OrdinalIgnoreCase);
			var changedCandidatePaths = new HashSet<string>(this._changedCandidatePaths, StringComparer.OrdinalIgnoreCase);
			var renameHistory = new List<RenameOperation>(this._renameHistory);

			this._dirtyPaths.Clear();
			this._changedCandidatePaths.Clear();
			this._renameHistory.Clear();
			this._lastWriteTimes.Clear();
			this._removedDuringReconcile.Clear();
			this._dbUpdatedPathsDuringReconcile.Clear();

			var reconcileGeneration = ++this._reconcileGeneration;
			var startDbGeneration = this._dbMutationGeneration;
			this._isReconciling = true;

			this.SplitExistingItemsLocked(dirtyPaths, renameHistory, out var scopedExistingItems, out var untouchedExistingItems);
			batch = new ReconcileBatch(
				dirtyPaths,
				changedCandidatePaths,
				renameHistory,
				scopedExistingItems,
				untouchedExistingItems,
				reconcileGeneration,
				startDbGeneration);
			return true;
		}
	}

	/// <summary>
	/// 現在保持している変更トリガーに対して必要な追加の安定待機時間を算出します。
	/// </summary>
	/// <returns>追加で待機すべき残り時間</returns>
	private TimeSpan CalculateRemainingStabilityDelayLocked() {
		var minRequiredTime = DateTime.UtcNow - this.StabilityDelay;
		var remaining = TimeSpan.Zero;
		foreach (var kvp in this._lastWriteTimes) {
			if (kvp.Value > minRequiredTime &&
				(this._changedCandidatePaths.Contains(kvp.Key)
					|| FileChangePathUtility.IsSelfOrDescendantOfAny(kvp.Key, this._dirtyPaths))) {
				var diff = kvp.Value - minRequiredTime;
				if (diff > remaining) {
					remaining = diff;
				}
			}
		}
		return remaining;
	}

	/// <summary>
	/// DB更新の競合を検出しつつ、最大リトライ回数まで差分計算とコミットを繰り返します。
	/// </summary>
	/// <param name="batch">差分計算バッチ</param>
	/// <param name="disposeToken">キャンセルトークン</param>
	/// <returns>結果を確定できた場合は true</returns>
	private async Task<bool> ExecuteReconcileWithRetriesAsync(ReconcileBatch batch, CancellationToken disposeToken) {
		for (var attempt = 0; attempt <= MaxDbGenerationRetryCount; attempt++) {
			disposeToken.ThrowIfCancellationRequested();

			var input = new ReconcileInput(
				batch.DirtyPaths,
				batch.RenameHistory,
				batch.ScopedExistingItems,
				batch.UntouchedExistingItems,
				batch.ChangedCandidatePaths);
			var result = await this._reconciler.ReconcileAsync(input, disposeToken).ConfigureAwait(false);

			var committed = this.TryCommitReconciledItems(
				batch.ScopedExistingItems,
				result.ReconciledItems,
				result.UpgradedUntouchedItems,
				batch.ReconcileGeneration,
				batch.StartDbGeneration);

			if (committed) {
				if (result.RetryPaths.Count > 0 || result.RetryRenames.Count > 0) {
					this.ScheduleRetryItems(result.RetryPaths, result.RetryRenames);
				}
				// 再解析の結果が上書きされないよう、先に知らせる
				if (result.CloudOnlyChanges.Count > 0) {
					this._cloudOnlyChanged.OnNext(result.CloudOnlyChanges);
				}
				if (result.ReanalyzeTargets.Count > 0) {
					this._reanalyzeRequested.OnNext(result.ReanalyzeTargets);
				}
				return true;
			}

			if (attempt < MaxDbGenerationRetryCount && !this.RefreshBatchOnDbMutation(batch)) {
				break;
			}
		}

		return false;
	}

	/// <summary>
	/// 差分計算中に割り込んだ DB 更新パスを取り込み、再評価用にバッチ状態を最新化します。
	/// </summary>
	/// <param name="batch">更新対象の差分計算バッチ</param>
	/// <returns>破棄されておらず再評価を続行できる場合は true</returns>
	private bool RefreshBatchOnDbMutation(ReconcileBatch batch) {
		lock (this._lock) {
			if (this._isDisposed) {
				return false;
			}
			foreach (var updatedPath in this._dbUpdatedPathsDuringReconcile) {
				batch.DirtyPaths.Add(updatedPath);
			}
			this._dbUpdatedPathsDuringReconcile.Clear();
			batch.StartDbGeneration = this._dbMutationGeneration;
			this.SplitExistingItemsLocked(
				batch.DirtyPaths,
				batch.RenameHistory,
				out var scopedExistingItems,
				out var untouchedExistingItems);
			batch.ScopedExistingItems = scopedExistingItems;
			batch.UntouchedExistingItems = untouchedExistingItems;
			return true;
		}
	}

	/// <summary>
	/// ロック中等で読み取れなかったファイルパスをリトライキューへ戻し、再実行をスケジュールします。
	/// </summary>
	/// <param name="retryPaths">再試行対象のパス一覧</param>
	/// <param name="retryRenames">再試行時に引き継ぐリネーム操作一覧</param>
	private void ScheduleRetryItems(List<string> retryPaths, List<RenameOperation> retryRenames) {
		TimeSpan retryDelay;
		CancellationToken retryToken;
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			foreach (var retryPath in retryPaths) {
				this._dirtyPaths.Add(retryPath);
				this._lastWriteTimes[retryPath] = DateTime.UtcNow;
			}
			if (retryRenames.Count > 0) {
				this._renameHistory.InsertRange(0, retryRenames);
			}
			retryDelay = this.StabilityDelay > TimeSpan.Zero ? this.StabilityDelay : TimeSpan.FromMilliseconds(200);
			retryToken = this.ResetDebounceTokenLocked();
		}
		this.LaunchDebouncedReconcile(retryDelay, retryToken);
	}

	/// <summary>
	/// コミットを完了できなかったバッチのトリガーを未処理キューへ戻し、再実行をスケジュールします。
	/// </summary>
	/// <param name="dirtyPaths">戻すダーティパス集合</param>
	/// <param name="changedCandidatePaths">戻す内容変更パス集合</param>
	/// <param name="renameHistory">戻すリネーム履歴</param>
	/// <param name="delay">再実行までの待機時間。省略時は安定待機時間（未設定なら 200ms）</param>
	private void RestoreFailedBatch(HashSet<string> dirtyPaths, HashSet<string> changedCandidatePaths, List<RenameOperation> renameHistory, TimeSpan? delay = null) {
		TimeSpan retryDelay;
		CancellationToken retryToken;
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			foreach (var p in dirtyPaths) {
				this._dirtyPaths.Add(p);
			}
			foreach (var p in changedCandidatePaths) {
				this._changedCandidatePaths.Add(p);
			}
			this._renameHistory.InsertRange(0, renameHistory);
			retryDelay = delay ?? (this.StabilityDelay > TimeSpan.Zero ? this.StabilityDelay : TimeSpan.FromMilliseconds(200));
			retryToken = this.ResetDebounceTokenLocked();
		}
		this.LaunchDebouncedReconcile(retryDelay, retryToken);
	}

	/// <summary>
	/// 未処理変更リストを、今回のトリガーで再評価すべきスコープ内アイテムと維持するスコープ外アイテムに分割します。
	/// </summary>
	/// <param name="dirtyPaths">トリガーとなったダーティパス集合</param>
	/// <param name="renameHistory">時系列のリネーム履歴</param>
	/// <param name="scopedExistingItems">再評価対象となる既存アイテム一覧</param>
	/// <param name="untouchedExistingItems">維持される既存アイテム一覧</param>
	private void SplitExistingItemsLocked(
		HashSet<string> dirtyPaths,
		List<RenameOperation> renameHistory,
		out List<FileChangeItem> scopedExistingItems,
		out List<FileChangeItem> untouchedExistingItems) {
		var triggerPaths = new HashSet<string>(dirtyPaths, StringComparer.OrdinalIgnoreCase);
		foreach (var op in renameHistory) {
			triggerPaths.Add(op.OldPath);
			triggerPaths.Add(op.NewPath);
		}

		scopedExistingItems = [];
		untouchedExistingItems = [];
		foreach (var existing in this.UnprocessedChanges) {
			if (IsExistingItemInScope(existing, triggerPaths)) {
				scopedExistingItems.Add(existing);
			} else {
				untouchedExistingItems.Add(existing);
			}
		}
	}

	/// <summary>
	/// 指定パスの読み取り失敗に対するリトライ回数を消費し、再試行を継続可能かを返します。
	/// </summary>
	/// <param name="path">対象ファイルパス</param>
	/// <returns>リトライ上限以内で再試行できる場合は true</returns>
	private bool TryConsumeRetrySlot(string path) {
		lock (this._lock) {
			var count = this._retryCounts.GetValueOrDefault(path, 0) + 1;
			if (count <= MaxFileReadRetryCount) {
				this._retryCounts[path] = count;
				return true;
			}
			this._retryCounts.Remove(path);
			return false;
		}
	}

	/// <summary>
	/// 指定パスの読み取りリトライ回数カウントをリセットします。
	/// </summary>
	/// <param name="path">対象ファイルパス</param>
	private void ResetRetryCount(string path) {
		lock (this._lock) {
			this._retryCounts.Remove(path);
		}
	}

	/// <summary>
	/// DB世代の競合および実行中の除外操作を考慮し、差分計算結果を <see cref="UnprocessedChanges"/> へ反映します。
	/// </summary>
	/// <param name="scopedExistingItems">今回の評価対象とした既存アイテム一覧</param>
	/// <param name="reconciledItems">新しく確定した変更アイテム一覧</param>
	/// <param name="upgradedUntouchedItems">Moved へ昇格した既存アイテムの置換ペア一覧</param>
	/// <param name="reconcileGeneration">今回の差分計算世代</param>
	/// <param name="startDbGeneration">差分計算開始時点の DB 更新世代</param>
	/// <returns>コミットに成功した（または破棄済みで終了する）場合は true、DB更新競合で再計算が必要な場合は false</returns>
	private bool TryCommitReconciledItems(
		List<FileChangeItem> scopedExistingItems,
		List<FileChangeItem> reconciledItems,
		List<(FileChangeItem OldItem, FileChangeItem NewItem)> upgradedUntouchedItems,
		long reconcileGeneration,
		long startDbGeneration) {
		lock (this._lock) {
			if (this._isDisposed) {
				return true;
			}

			if (this._dbMutationGeneration != startDbGeneration) {
				return false;
			}

			var removedKeys = this._removedDuringReconcile
				.Where(r => r.Generation == reconcileGeneration)
				.Select(r => ChangeItemKey.Create(r.Item))
				.ToHashSet();

			bool IsRemovedInGeneration(FileChangeItem item) {
				return removedKeys.Contains(ChangeItemKey.Create(item));
			}

			var filteredReconciled = reconciledItems
				.Where(item => !IsRemovedInGeneration(item))
				.ToList();

			var toRemove = new List<FileChangeItem>();
			var toAdd = new List<FileChangeItem>();
			var matchedReconciled = new HashSet<FileChangeItem>();
			var reconciledByKey = filteredReconciled.ToLookup(ChangeItemKey.Create);

			foreach (var existing in scopedExistingItems) {
				var equivalent = reconciledByKey[ChangeItemKey.Create(existing)]
					.FirstOrDefault(r => !matchedReconciled.Contains(r) && AreEquivalent(existing, r));
				if (equivalent != null) {
					matchedReconciled.Add(equivalent);
				} else {
					toRemove.Add(existing);
				}
			}

			foreach (var item in filteredReconciled) {
				if (!matchedReconciled.Contains(item)) {
					toAdd.Add(item);
				}
			}

			foreach (var (oldItem, newItem) in upgradedUntouchedItems) {
				if (IsRemovedInGeneration(oldItem) || IsRemovedInGeneration(newItem)) {
					continue;
				}
				toRemove.Add(oldItem);
				toAdd.Add(newItem);
			}

			this.RemoveUnprocessedChangesLocked(toRemove);
			this.AddUnprocessedChangesLocked(toAdd);

			return true;
		}
	}

	/// <summary>
	/// 既存の未処理アイテムが今回のトリガーパス集合の影響範囲に含まれるかを判定します。
	/// </summary>
	/// <param name="existing">判定対象の既存アイテム</param>
	/// <param name="triggerPaths">トリガーとなったパス集合</param>
	/// <returns>影響範囲に含まれる場合は true</returns>
	private static bool IsExistingItemInScope(FileChangeItem existing, HashSet<string> triggerPaths) {
		return FileChangePathUtility.IsSelfOrDescendantOfAny(existing.OldPath, triggerPaths)
			|| FileChangePathUtility.IsSelfOrDescendantOfAny(existing.NewPath, triggerPaths);
	}

	/// <summary>
	/// 監視が止まっていた間の変化を取りこぼしているかもしれない、フォルダーの中の未処理の変更を調べ直します。
	/// </summary>
	/// <param name="folderPath">監視を再開したフォルダー。</param>
	public void ReevaluatePendingChanges(string folderPath) {
		lock (this._lock) {
			if (this._isDisposed) {
				return;
			}
			var paths = this.UnprocessedChanges
				.SelectMany(x => new[] { x.OldPath, x.NewPath })
				.Where(x => FileChangePathUtility.IsSelfOrDescendant(x, folderPath))
				.Select(FileChangePathUtility.NormalizePath)
				.ToArray();
			if (paths.Length == 0) {
				return;
			}
			this._dirtyPaths.UnionWith(paths);
		}
		this.ScheduleReconcile();
	}

	/// <summary>
	/// 未処理の変更の一覧から、指定した変更を除きます（ロック取得済みで呼び出し）。
	/// </summary>
	/// <param name="items">除く変更。</param>
	private void RemoveUnprocessedChangesLocked(List<FileChangeItem> items) {
		foreach (var item in items.Where(x => x.ChangeType == FileChangeType.Added)) {
			this._pendingAddedPaths.Remove(FileChangePathUtility.NormalizePath(item.NewPath));
		}
		if (items.Count < BulkRemoveThreshold) {
			this.UnprocessedChanges.RemoveRange(items);
			return;
		}
		// 1 件ずつ除くと件数の 2 乗の時間がかかり、画面への通知も 1 件ごとになるため、残すものを入れ直す
		var removed = items.ToHashSet();
		var remaining = this.UnprocessedChanges.Where(x => !removed.Contains(x)).ToArray();
		this.UnprocessedChanges.Clear();
		if (remaining.Length > 0) {
			this.UnprocessedChanges.AddRange(remaining);
		}
	}

	/// <summary>
	/// 未処理の変更の一覧へ、指定した変更を加えます（ロック取得済みで呼び出し）。
	/// </summary>
	/// <param name="items">加える変更。</param>
	private void AddUnprocessedChangesLocked(List<FileChangeItem> items) {
		if (items.Count == 0) {
			return;
		}
		foreach (var item in items.Where(x => x.ChangeType == FileChangeType.Added)) {
			this._pendingAddedPaths.Add(FileChangePathUtility.NormalizePath(item.NewPath));
		}
		this.UnprocessedChanges.AddRange(items);
	}

	/// <summary>
	/// 同じ変更（対象アイテム・変更種別・OldPath・NewPath が同じもの）かどうかを比べるためのキーです。
	/// </summary>
	/// <param name="MediaItemId">対象のメディアアイテム ID。</param>
	/// <param name="ChangeType">変更種別。</param>
	/// <param name="OldPath">正規化した変更前のパス。</param>
	/// <param name="NewPath">正規化した変更後のパス。</param>
	private readonly record struct ChangeItemKey(long? MediaItemId, FileChangeType ChangeType, string OldPath, string NewPath) {
		/// <summary>
		/// 変更からキーを作ります。
		/// </summary>
		/// <param name="item">変更。</param>
		/// <returns>キー。</returns>
		public static ChangeItemKey Create(FileChangeItem item) {
			return new ChangeItemKey(
				item.MediaItemId,
				item.ChangeType,
				FileChangePathUtility.NormalizePath(item.OldPath),
				FileChangePathUtility.NormalizePath(item.NewPath));
		}
	}

	/// <summary>
	/// 2つの <see cref="FileChangeItem"/> のすべての主要フィールドが等価かを判定します。
	/// </summary>
	/// <param name="a">比較対象 A</param>
	/// <param name="b">比較対象 B</param>
	/// <returns>内容が完全に等価である場合は true</returns>
	private static bool AreEquivalent(FileChangeItem a, FileChangeItem b) {
		return a.MediaItemId == b.MediaItemId
			&& a.ChangeType == b.ChangeType
			&& string.Equals(a.OldPath, b.OldPath, StringComparison.Ordinal)
			&& string.Equals(a.NewPath, b.NewPath, StringComparison.Ordinal)
			&& a.FileSize == b.FileSize
			&& a.ModifiedTime == b.ModifiedTime
			&& a.IsMatchedWithoutHash == b.IsMatchedWithoutHash
			&& string.Equals(a.OldHash, b.OldHash, StringComparison.Ordinal)
			&& string.Equals(a.NewHash, b.NewHash, StringComparison.Ordinal);
	}

	/// <summary>
	/// リソースを破棄します。
	/// </summary>
	/// <param name="disposing">マネージドリソースを破棄するかどうか</param>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			var shouldDispose = false;
			lock (this._lock) {
				if (!this._isDisposed) {
					this._isDisposed = true;
					this._debounceCts?.Cancel();
					this._debounceCts?.Dispose();
					this._debounceCts = null;
					shouldDispose = true;
				}
			}
			if (shouldDispose) {
				this._disposeCts.Cancel();
				this._disposeCts.Dispose();
				this._processLock.Dispose();
			}
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// 1回の差分計算サイクルで扱う入力スナップショットおよび世代情報を保持するバッチクラスです。
	/// </summary>
	private sealed class ReconcileBatch {
		/// <summary>
		/// <see cref="ReconcileBatch"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="dirtyPaths">変更トリガーとなったパス集合</param>
		/// <param name="renameHistory">時系列のリネーム履歴</param>
		/// <param name="scopedExistingItems">再評価対象となる既存アイテム一覧</param>
		/// <param name="untouchedExistingItems">維持する既存アイテム一覧</param>
		/// <param name="reconcileGeneration">差分計算世代</param>
		/// <param name="startDbGeneration">開始時の DB 更新世代</param>
		public ReconcileBatch(
			HashSet<string> dirtyPaths,
			HashSet<string> changedCandidatePaths,
			List<RenameOperation> renameHistory,
			List<FileChangeItem> scopedExistingItems,
			List<FileChangeItem> untouchedExistingItems,
			long reconcileGeneration,
			long startDbGeneration) {
			this.DirtyPaths = dirtyPaths;
			this.ChangedCandidatePaths = changedCandidatePaths;
			this.RenameHistory = renameHistory;
			this.ScopedExistingItems = scopedExistingItems;
			this.UntouchedExistingItems = untouchedExistingItems;
			this.ReconcileGeneration = reconcileGeneration;
			this.StartDbGeneration = startDbGeneration;
		}

		/// <summary>
		/// 変更トリガーとなったパス集合
		/// </summary>
		public HashSet<string> DirtyPaths {
			get;
		}

		/// <summary>
		/// 内容変更通知を受けたパス集合
		/// </summary>
		public HashSet<string> ChangedCandidatePaths {
			get;
		}

		/// <summary>
		/// 時系列のリネーム履歴
		/// </summary>
		public List<RenameOperation> RenameHistory {
			get;
		}

		/// <summary>
		/// 再評価対象となる既存アイテム一覧
		/// </summary>
		public List<FileChangeItem> ScopedExistingItems {
			get;
			set;
		}

		/// <summary>
		/// 評価対象外として維持する既存アイテム一覧
		/// </summary>
		public List<FileChangeItem> UntouchedExistingItems {
			get;
			set;
		}

		/// <summary>
		/// このバッチの差分計算世代
		/// </summary>
		public long ReconcileGeneration {
			get;
		}

		/// <summary>
		/// 評価開始時点の DB 更新世代
		/// </summary>
		public long StartDbGeneration {
			get;
			set;
		}
	}
}