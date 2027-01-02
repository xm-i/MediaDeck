using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.BackgroundWorkers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaDeck.Core.Services.FileStatusUpdater;

/// <summary>
/// ファイルシステム上の状態をデータベースのメディアアイテム情報へ反映するサービスです。
/// </summary>
/// <remarks>
/// <para>
/// ファイル状態の確認は「全件を走査する 1 つのジョブ」のため、項目ごとのキューではなく、
/// ジョブ 1 件だけを扱う <see cref="BackgroundWorker{TItem}"/>（同時実行数 1、処理待ちの重複排除あり）で実行します。
/// 実行待ちの間に何度開始しても 1 回にまとまります。
/// </para>
/// <para>
/// ワーカー自体の件数はジョブ単位（0/1）になるため、ステータスバーにはファイル単位の進捗を表示できるよう、
/// このクラスが <see cref="IBackgroundWorker"/> を実装し、件数はファイル単位、キュー・キャンセルは内部ワーカーに委譲します。
/// </para>
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class FileStatusUpdaterService : ServiceBase, IBackgroundWorker {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IFileHashUpdaterService _fileHashUpdaterService;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly FileRegistrar? _fileRegistrar;
	private readonly CloudOnlyFilePolicy? _cloudOnlyFiles;
	private readonly BackgroundWorker<Unit> _worker;
	private readonly BackgroundWorkPriorityGate? _priorityGate;
	private readonly ILogger _logger;

	/// <summary>
	/// FileStatusUpdaterServiceクラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="fileHashUpdaterService">ファイルハッシュ更新サービス</param>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="logger">ロガー（省略可）</param>
	/// <param name="priorityGate">優先度制御の関所（省略時は優先度制御なし）</param>
	/// <param name="fileRegistrar">ファイル登録・再解析サービス（省略可）</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時はダウンロードしない設定として扱う）</param>
	public FileStatusUpdaterService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IFileHashUpdaterService fileHashUpdaterService,
		IMediaItemTypeService mediaItemTypeService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		ILogger<FileStatusUpdaterService>? logger = null,
		BackgroundWorkPriorityGate? priorityGate = null,
		FileRegistrar? fileRegistrar = null,
		CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		this._dbFactory = dbFactory;
		this._priorityGate = priorityGate;
		this._fileHashUpdaterService = fileHashUpdaterService;
		this._mediaItemTypeService = mediaItemTypeService;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._fileRegistrar = fileRegistrar;
		this._cloudOnlyFiles = cloudOnlyFiles;
		this._logger = (ILogger?)logger ?? NullLogger.Instance;

		this.TargetCount = new ReactiveProperty<long>().AddTo(this.CompositeDisposable);
		this.CompletedCount = new ReactiveProperty<long>().AddTo(this.CompositeDisposable);
		this._worker = new BackgroundWorker<Unit>(
			"FileStatusUpdate",
			this._logger,
			(_, ct) => this.UpdateFileInfo(ct),
			new BackgroundWorkerOptions<Unit> {
				Priority = BackgroundLaneSettings.FileStatusPriority,
				PriorityGate = priorityGate,
				DeduplicatePendingItems = true,
			}).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public string Name {
		get {
			return this._worker.Name;
		}
	}

	/// <summary>
	/// 更新対象の総数です。
	/// </summary>
	public ReactiveProperty<long> TargetCount {
		get;
	}

	/// <summary>
	/// 更新確認が完了した件数です。
	/// </summary>
	public ReactiveProperty<long> CompletedCount {
		get;
	}

	/// <summary>
	/// 未処理（実行待ち＋実行中）のジョブ数です。
	/// </summary>
	public int OutstandingCount {
		get {
			return this._worker.OutstandingCount;
		}
	}

	/// <summary>
	/// 実行待ち・実行中のジョブが無いかどうか
	/// </summary>
	public bool IsIdle {
		get {
			return this._worker.IsIdle;
		}
	}

	/// <summary>
	/// ファイル状態の更新を開始します。実行待ちのジョブがある場合は 1 回にまとめます。
	/// </summary>
	public void Start() {
		this._worker.Enqueue(Unit.Default);
	}

	/// <summary>
	/// 実行中・実行待ちのファイル状態更新をキャンセルしてから、改めて開始します。
	/// </summary>
	public void Restart() {
		this.Cancel();
		this.Start();
	}

	/// <summary>
	/// 実行中・実行待ちのファイル状態更新をキャンセルし、件数表示を 0 に戻します。
	/// </summary>
	public void Cancel() {
		this._worker.Cancel();
		this.ResetCounts();
	}

	/// <inheritdoc />
	public Task StopAsync() {
		return this._worker.StopAsync();
	}

	/// <summary>
	/// 件数表示を 0 に戻します。
	/// </summary>
	private void ResetCounts() {
		this.TargetCount.Value = 0;
		this.CompletedCount.Value = 0;
	}

	/// <summary>
	/// ファイルシステム上の状態を確認し、必要なデータベース更新とハッシュ更新キューへの追加を行います。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	public async Task UpdateFileInfo(CancellationToken ct = default) {
		var isCompleted = false;
		try {
			await this.UpdateFileInfoCoreAsync(ct);
			isCompleted = !ct.IsCancellationRequested;
		} finally {
			// キャンセルや例外で途中で終わったときは、件数が残って「実行中」や「完了」の表示にならないよう 0 に戻す
			if (!isCompleted) {
				this.ResetCounts();
			}
		}
	}

	/// <summary>
	/// ファイル状態の確認とデータベース更新、ハッシュ更新キューへの追加の本体です。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	private async Task UpdateFileInfoCoreAsync(CancellationToken ct) {
		// 1. 全アイテムの情報を一気にメモリに読み込む
		List<MediaItemBasicInfo> items;
		await using (var db = await this._dbFactory.CreateDbContextAsync(ct)) {
			items = await db.MediaItems
				.Select(x => new MediaItemBasicInfo(
					x.MediaItemId,
					x.FilePath,
					x.MediaType,
					x.IsExists,
					x.FileSize,
					x.CreationTime,
					x.ModifiedTime,
					x.LastAccessTime,
					x.PreHashUpdatedTime,
					x.HealthStatus,
					x.IsCloudOnly
				))
				.AsNoTracking()
				.ToListAsync(ct);
		}

		this.TargetCount.Value = items.Count;
		this.CompletedCount.Value = 0;

		var updates = new List<FileStatusUpdateInfo>();
		var hashUpdateIds = new List<long>();
		var reanalyzeTargets = new List<(long MediaItemId, string FilePath)>();
		var cloudOnlyStates = new Dictionary<long, bool>();

		// 2. 状態チェックフェーズ (DBアクセスなし、ディスクI/Oのみ)
		var checkedCount = 0;
		foreach (var item in items) {
			if (ct.IsCancellationRequested) {
				return;
			}
			if (checkedCount++ % BackgroundLaneSettings.FileStatusPriorityCheckInterval == 0) {
				await this.WaitForHighPriorityIdleAsync(ct);
			}

			var mediaItemTypeProvider = this._mediaItemTypeService.GetMediaItemTypeProvider(item.MediaType);
			MediaItemPathStatus pathStatus;
			try {
				pathStatus = mediaItemTypeProvider.GetPathStatus(item.FilePath);
			} catch (Exception ex) {
				// 1 件の状態を読めないだけで、残りのファイルの確認まで止めない。実際の状態が分からないため、記録は変えない
				this._logger.LogWarning(ex, "Failed to read the file status. Skipping: {FilePath}", item.FilePath);
				this.CompletedCount.Value++;
				continue;
			}

			// クラウドにしかないファイルは、読むとダウンロードが始まるため、ダウンロードしてよい設定の場合を除いて中身を読まない
			var canRead = !pathStatus.IsCloudOnly || this._cloudOnlyFiles is { CanDownloadInBackground: true };
			var isErrorFileChanged = item.HealthStatus == FileHealthStatus.ReadError
				&& item.MediaType != MediaType.FolderGroup
				&& IsContentChanged(item, pathStatus);
			// エラー状態のファイルがサイズまたは更新日時を変えて更新された場合と、未読み込みのファイルがダウンロードされた場合は、直接メタデータを書き換えずに再解析キューへ戻す
			if ((isErrorFileChanged && canRead) || (item.HealthStatus == FileHealthStatus.NotRead && pathStatus is { Exists: true, IsCloudOnly: false })) {
				reanalyzeTargets.Add((item.MediaItemId, item.FilePath));
			} else if (HasStatusChanged(item, pathStatus)) {
				updates.Add(new FileStatusUpdateInfo(
					item.MediaItemId,
					item.FilePath,
					pathStatus.Exists,
					pathStatus.Exists ? pathStatus.FileSize : item.FileSize,
					pathStatus.Exists ? pathStatus.CreationTime : item.CreationTime,
					pathStatus.Exists ? pathStatus.ModifiedTime : item.ModifiedTime,
					pathStatus.Exists ? pathStatus.LastAccessTime : item.LastAccessTime,
					IsContentChanged(item, pathStatus),
					pathStatus.Exists ? pathStatus.IsCloudOnly : item.IsCloudOnly,
					isErrorFileChanged
				));
				if (pathStatus.Exists && item.IsCloudOnly != pathStatus.IsCloudOnly) {
					cloudOnlyStates[item.MediaItemId] = pathStatus.IsCloudOnly;
				}
			}

			if (canRead && NeedsHashUpdate(item, pathStatus)) {
				hashUpdateIds.Add(item.MediaItemId);
			}

			this.CompletedCount.Value++;
		}

		// 3. 更新フェーズ (ExecuteUpdate を使用してフェッチなしで直接更新)
		if (updates.Count > 0) {
			foreach (var updateChunk in updates.Chunk(100)) {
				if (ct.IsCancellationRequested) {
					return;
				}
				await this.WaitForHighPriorityIdleAsync(ct);

				await this._databaseWriteCoordinator.ExecuteAsync(async writeCt => {
					await using var db = await this._dbFactory.CreateDbContextAsync(writeCt);
					await using var transaction = await db.Database.BeginTransactionAsync(writeCt);
					await ApplyUpdateChunkAsync(db, updateChunk, writeCt);
					await transaction.CommitAsync(writeCt);
				}, ct);
			}
		}

		if (ct.IsCancellationRequested) {
			return;
		}

		if (cloudOnlyStates.Count > 0) {
			FileNotifications.CloudOnlyStatesChanged.OnNext(cloudOnlyStates);
		}

		foreach (var mediaItemId in hashUpdateIds) {
			this._fileHashUpdaterService.EnqueueHashUpdate(mediaItemId);
		}

		if (reanalyzeTargets.Count > 0) {
			this._fileRegistrar?.EnqueueReanalyzeRange(reanalyzeTargets);
		}

		// PreHash更新がなかった場合もFullHashのチェックを行う
		await this._fileHashUpdaterService.CheckAndEnqueueFullHashUpdatesAsync(ct);
	}

	/// <summary>
	/// 高優先度の処理（ファイル登録・メタデータ更新など）が動いている間は待機します。
	/// 全件走査は 1 つの長いジョブのため、ワーカーの項目単位の待機に加えて、走査の途中でも譲ります。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	private Task WaitForHighPriorityIdleAsync(CancellationToken ct) {
		return this._priorityGate?.WaitForHighPriorityIdleAsync(ct) ?? Task.CompletedTask;
	}

	/// <summary>
	/// データベース上のファイル状態とファイルシステム上の状態に差分があるかどうかを判定します。
	/// </summary>
	/// <param name="item">データベース上のアイテム情報</param>
	/// <param name="pathStatus">ファイルシステム上の状態</param>
	/// <returns>更新が必要な場合は true、それ以外は false</returns>
	private static bool HasStatusChanged(MediaItemBasicInfo item, MediaItemPathStatus pathStatus) {
		if (item.IsExists != pathStatus.Exists) {
			return true;
		}

		if (!pathStatus.Exists) {
			return false;
		}

		return item.FileSize != pathStatus.FileSize
			|| item.CreationTime != pathStatus.CreationTime
			|| item.ModifiedTime != pathStatus.ModifiedTime
			|| item.LastAccessTime != pathStatus.LastAccessTime
			|| item.IsCloudOnly != pathStatus.IsCloudOnly;
	}

	/// <summary>
	/// ハッシュ値（PreHash）の再計算をキューへ追加する必要があるかどうかを判定します。
	/// </summary>
	/// <param name="item">データベース上のアイテム情報</param>
	/// <param name="pathStatus">ファイルシステム上の状態</param>
	/// <returns>ハッシュ更新が必要な場合は true、それ以外は false</returns>
	private static bool NeedsHashUpdate(MediaItemBasicInfo item, MediaItemPathStatus pathStatus) {
		return pathStatus.Exists
			&& item.HealthStatus == FileHealthStatus.Normal
			&& item.MediaType != MediaType.FolderGroup
			&& (item.PreHashUpdatedTime == null || item.PreHashUpdatedTime < pathStatus.ModifiedTime || IsContentChanged(item, pathStatus));
	}

	/// <summary>
	/// 記録したあとにファイルの中身が変わったとみなせるかどうかを判定します。
	/// 更新日時が古いファイルに差し替えられた場合は、ハッシュを計算した日時との比較だけでは分からないため、記録との違いで判定します。
	/// </summary>
	/// <param name="item">データベース上のアイテム情報</param>
	/// <param name="pathStatus">ファイルシステム上の状態</param>
	/// <returns>サイズか更新日時が記録と違う場合は true</returns>
	private static bool IsContentChanged(MediaItemBasicInfo item, MediaItemPathStatus pathStatus) {
		return pathStatus.Exists
			&& (item.FileSize != pathStatus.FileSize || item.ModifiedTime != pathStatus.ModifiedTime);
	}

	/// <summary>
	/// 1チャンク分のファイル状態更新をデータベースへ適用します。
	/// スキャン中に別処理でリネームされたアイテムを誤って上書きしないよう、現在のFilePathが一致するもののみ更新します。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="updateChunk">更新対象チャンク</param>
	/// <param name="ct">キャンセルトークン</param>
	private static async Task ApplyUpdateChunkAsync(MediaDeckDbContext db, FileStatusUpdateInfo[] updateChunk, CancellationToken ct) {
		foreach (var info in updateChunk.Where(x => x.IsExists)) {
			await db.MediaItems
				.Where(x => x.MediaItemId == info.MediaItemId && x.FilePath == info.FilePath)
				.ExecuteUpdateAsync(s => s
					.SetProperty(m => m.IsExists, info.IsExists)
					.SetProperty(m => m.FileSize, info.FileSize)
					.SetProperty(m => m.CreationTime, info.CreationTime)
					.SetProperty(m => m.ModifiedTime, info.ModifiedTime)
					.SetProperty(m => m.LastAccessTime, info.LastAccessTime)
					.SetProperty(m => m.IsCloudOnly, info.IsCloudOnly)
					// 中身が変わったのに読めないため、前の中身のエラーを消して、ダウンロードされたときに読み込む
					.SetProperty(m => m.HealthStatus, m => info.BecomesUnread ? FileHealthStatus.NotRead : m.HealthStatus)
					.SetProperty(m => m.ErrorMessage, m => info.BecomesUnread ? null : m.ErrorMessage)
					// 中身が変わったファイルの FullHash を残すと、内容の違うファイルが重複として検出されてしまう
					.SetProperty(m => m.PreHashUpdatedTime, m => info.IsContentChanged ? null : m.PreHashUpdatedTime)
					.SetProperty(m => m.FullHash, m => info.IsContentChanged ? null : m.FullHash)
					.SetProperty(m => m.FullHashUpdatedTime, m => info.IsContentChanged ? null : m.FullHashUpdatedTime),
				ct);
		}

		var missingItems = updateChunk.Where(x => !x.IsExists).ToArray();
		if (missingItems.Length > 0) {
			var expectedPathById = missingItems.ToDictionary(x => x.MediaItemId, x => x.FilePath);
			var missingIds = expectedPathById.Keys.ToArray();

			var currentItems = await db.MediaItems
				.AsNoTracking()
				.Where(x => missingIds.Contains(x.MediaItemId))
				.Select(x => new { x.MediaItemId, x.FilePath })
				.ToListAsync(ct);

			var unchangedMissingIds = currentItems
				.Where(x => expectedPathById.TryGetValue(x.MediaItemId, out var expectedPath)
					&& string.Equals(x.FilePath, expectedPath, StringComparison.OrdinalIgnoreCase))
				.Select(x => x.MediaItemId)
				.ToArray();

			if (unchangedMissingIds.Length > 0) {
				await db.MediaItems
					.Where(x => unchangedMissingIds.Contains(x.MediaItemId))
					.ExecuteUpdateAsync(s => s
						.SetProperty(m => m.IsExists, false),
					ct);
			}
		}
	}

	private record FileStatusUpdateInfo(
		long MediaItemId,
		string FilePath,
		bool IsExists,
		long FileSize,
		DateTime CreationTime,
		DateTime ModifiedTime,
		DateTime LastAccessTime,
		bool IsContentChanged,
		bool IsCloudOnly,
		bool BecomesUnread
	);

	private record MediaItemBasicInfo(
		long MediaItemId,
		string FilePath,
		MediaType MediaType,
		bool IsExists,
		long FileSize,
		DateTime CreationTime,
		DateTime ModifiedTime,
		DateTime LastAccessTime,
		DateTime? PreHashUpdatedTime,
		FileHealthStatus HealthStatus,
		bool IsCloudOnly
	);
}