using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.BackgroundWorkers;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.FileHashUpdater;

/// <summary>
/// メディアアイテムのハッシュ値（PreHashおよびFullHash）を管理し、更新するクラス。
/// PreHashは高速な部分ハッシュで、FullHashは完全なファイルハッシュ。
/// PreHashが重複する場合にのみFullHashを計算し、重複がなくなった場合はFullHashをクリアする。
/// クラウドにしかないファイルは、ダウンロードしてよい設定の場合を除いて計算しない。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IFileHashUpdaterService))]
public class FileHashUpdaterService : ServiceBase, IFileHashUpdaterService {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly CloudOnlyFilePolicy? _cloudOnlyFiles;
	private readonly BackgroundWorker<long> _preHashWorker;
	private readonly BackgroundWorker<long> _fullHashWorker;

	/// <summary>
	/// PreHash更新ワーカー
	/// </summary>
	public IBackgroundWorker PreHashWorker {
		get {
			return this._preHashWorker;
		}
	}

	/// <summary>
	/// FullHash更新ワーカー
	/// </summary>
	public IBackgroundWorker FullHashWorker {
		get {
			return this._fullHashWorker;
		}
	}

	/// <summary>
	/// PreHash更新の対象となるファイルの総数
	/// </summary>
	public ReactiveProperty<long> TargetCount {
		get {
			return this._preHashWorker.TargetCount;
		}
	}

	/// <summary>
	/// PreHash更新が完了したファイルの数
	/// </summary>
	public ReactiveProperty<long> CompletedCount {
		get {
			return this._preHashWorker.CompletedCount;
		}
	}

	/// <summary>
	/// FullHash更新の対象となるファイルの総数
	/// </summary>
	public ReactiveProperty<long> FullHashTargetCount {
		get {
			return this._fullHashWorker.TargetCount;
		}
	}

	/// <summary>
	/// FullHash更新が完了したファイルの数
	/// </summary>
	public ReactiveProperty<long> FullHashCompletedCount {
		get {
			return this._fullHashWorker.CompletedCount;
		}
	}

	/// <summary>
	/// FileHashUpdaterServiceクラスの新しいインスタンスを初期化する。
	/// PreHash / FullHash それぞれのワーカー（並行数・優先度は <see cref="BackgroundLaneSettings"/>）を生成する。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="logger">ロガー</param>
	/// <param name="priorityGate">優先度制御の関所（省略時は優先度制御なし）</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時はクラウドにしかないかどうかを確かめない）</param>
	public FileHashUpdaterService(IDbContextFactory<MediaDeckDbContext> dbFactory, IDatabaseWriteCoordinator databaseWriteCoordinator, ILogger<FileHashUpdaterService> logger, BackgroundWorkPriorityGate? priorityGate = null, CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		this._cloudOnlyFiles = cloudOnlyFiles;
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._preHashWorker = new BackgroundWorker<long>(
			"PreHash",
			logger,
			this.UpdatePreHashAsync,
			new BackgroundWorkerOptions<long> {
				MaxConcurrency = BackgroundLaneSettings.PreHashConcurrency,
				Priority = BackgroundLaneSettings.PreHashPriority,
				PriorityGate = priorityGate,
				DeduplicatePendingItems = true,
				OnIdleAsync = this.OnPreHashQueueDrainedAsync,
			}).AddTo(this.CompositeDisposable);
		this._fullHashWorker = new BackgroundWorker<long>(
			"FullHash",
			logger,
			this.UpdateFullHashAsync,
			new BackgroundWorkerOptions<long> {
				MaxConcurrency = BackgroundLaneSettings.FullHashConcurrency,
				Priority = BackgroundLaneSettings.FullHashPriority,
				PriorityGate = priorityGate,
				DeduplicatePendingItems = true,
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 指定されたメディアアイテムのPreHash更新をキューに追加する
	/// </summary>
	/// <param name="MediaItemId">メディアアイテムID</param>
	public void EnqueueHashUpdate(long MediaItemId) {
		this._preHashWorker.Enqueue(MediaItemId);
	}

	/// <summary>
	/// 複数のメディアアイテムのPreHash更新をキューに一括追加する
	/// </summary>
	/// <param name="MediaItemIds">メディアアイテムIDのコレクション</param>
	public void EnqueueHashUpdateRange(IEnumerable<long> MediaItemIds) {
		this._preHashWorker.EnqueueRange(MediaItemIds);
	}

	/// <summary>
	/// 複数のメディアアイテムのFullHash更新をキューに一括追加する
	/// </summary>
	/// <param name="mediaItemIds">メディアアイテムIDのコレクション</param>
	internal void EnqueueFullHashUpdateRange(IEnumerable<long> mediaItemIds) {
		this._fullHashWorker.EnqueueRange(mediaItemIds);
	}

	/// <summary>
	/// PreHash更新キューが空の場合に、重複PreHashのチェックとFullHash管理を実行する
	/// </summary>
	public async Task CheckAndEnqueueFullHashUpdatesAsync(CancellationToken ct = default) {
		// PreHash更新が処理中・処理待ちでない場合のみ、重複PreHashのFullHashチェックを行う
		// （処理中の場合は PreHash キューが空になった時点で同じチェックが行われる）
		if (this._preHashWorker.IsIdle) {
			await this.EnqueueDuplicatePreHashForFullHashAsync(ct).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// 存在する全メディアアイテムのPreHash更新をキューに追加する。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	public async Task EnqueueAllHashUpdatesAsync(CancellationToken ct = default) {
		List<long> ids;
		await using (var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false)) {
			ids = await this.WhereReadable(WhereHashTarget(db.MediaItems))
				.Select(m => m.MediaItemId)
				.ToListAsync(ct)
				.ConfigureAwait(false);
		}

		this.EnqueueHashUpdateRange(ids);
	}

	/// <summary>
	/// 1 件のメディアアイテムのPreHashを更新する。
	/// 前回の計算から中身が変わっている場合は、計算し直すまで古い内容の重複と扱われないよう、FullHashも同時にクリアする。
	/// 例外はワーカー側でログ出力される。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="ct">キャンセルトークン</param>
	internal async Task UpdatePreHashAsync(long mediaItemId, CancellationToken ct) {
		ct.ThrowIfCancellationRequested();
		var filePath = await this.FindTargetFilePathAsync(mediaItemId, ct).ConfigureAwait(false);
		if (filePath == null) {
			return;
		}

		// 読み込みの途中で書き込まれた場合に、次の確認で古いと分かるよう、読み込む前の時刻を記録する
		var startedAt = DateTime.Now;
		var lastWriteTime = File.GetLastWriteTime(filePath);
		var hash = FileHashUtility.ComputeFileHash(filePath);

		// PreHash は先頭だけのハッシュのため、変わっていなくても、FullHash を計算したあとに書き込まれていれば古いとみなす
		await this.UpdateColumnsAsync(mediaItemId, x => x
			.SetProperty(m => m.PreHash, hash)
			.SetProperty(m => m.PreHashUpdatedTime, startedAt)
			.SetProperty(m => m.FullHash, m => m.PreHash == hash && m.FullHashUpdatedTime >= lastWriteTime ? m.FullHash : null)
			.SetProperty(m => m.FullHashUpdatedTime, m => m.PreHash == hash && m.FullHashUpdatedTime >= lastWriteTime ? m.FullHashUpdatedTime : null), ct).ConfigureAwait(false);
	}

	/// <summary>
	/// ハッシュを計算するファイルのパスを取得する。
	/// メタデータなどの大きな列を読まないよう、パスだけを読み込む。
	/// クラウドにしかないかどうかは、記録したあとに変わっていることがあるため、ファイルの今の状態で確かめる。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>ファイルのパス。登録がない場合や、計算の対象にならない場合は null</returns>
	private async Task<string?> FindTargetFilePathAsync(long mediaItemId, CancellationToken ct) {
		await using var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
		var filePath = await WhereHashTarget(db.MediaItems)
			.Where(m => m.MediaItemId == mediaItemId)
			.Select(m => m.FilePath)
			.FirstOrDefaultAsync(ct)
			.ConfigureAwait(false);
		return filePath is null || this._cloudOnlyFiles?.CanReadInBackground(filePath) is false ? null : filePath;
	}

	/// <summary>
	/// 指定した列だけを、レコードを読み込まずに更新する。更新前に削除されていた場合は何もしない。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="setColumns">更新する列と値</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task UpdateColumnsAsync(long mediaItemId, Action<UpdateSettersBuilder<MediaItem>> setColumns, CancellationToken ct) {
		await this._databaseWriteCoordinator.ExecuteAsync(async writeCt => {
			await using var db = await this._dbFactory.CreateDbContextAsync(writeCt).ConfigureAwait(false);
			await db.MediaItems
				.Where(m => m.MediaItemId == mediaItemId)
				.ExecuteUpdateAsync(setColumns, writeCt)
				.ConfigureAwait(false);
		}, ct).ConfigureAwait(false);
	}

	/// <summary>
	/// ハッシュの計算対象になる、読み取れる状態のファイルだけに絞り込む。
	/// </summary>
	/// <param name="query">絞り込むクエリ</param>
	/// <returns>絞り込んだクエリ</returns>
	private static IQueryable<MediaItem> WhereHashTarget(IQueryable<MediaItem> query) {
		return query.Where(m => m.IsExists && m.HealthStatus == FileHealthStatus.Normal && m.MediaType != MediaType.FolderGroup);
	}

	/// <summary>
	/// 中身を読んでよい状態で記録されているファイルだけに絞り込む。ダウンロードしてよい設定の場合は絞り込まない。
	/// </summary>
	/// <param name="query">絞り込むクエリ</param>
	/// <returns>絞り込んだクエリ</returns>
	private IQueryable<MediaItem> WhereReadable(IQueryable<MediaItem> query) {
		return this._cloudOnlyFiles is { CanDownloadInBackground: false } ? query.Where(m => !m.IsCloudOnly) : query;
	}

	/// <summary>
	/// PreHashキューが空になった時点で、重複PreHashを持つレコードのFullHash生成を予約し、
	/// 重複がなくなったレコードのFullHashをクリアする。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	private async Task OnPreHashQueueDrainedAsync(CancellationToken ct) {
		await this.ClearFullHashForNonDuplicatePreHashAsync(ct).ConfigureAwait(false);
		await this.EnqueueDuplicatePreHashForFullHashAsync(ct).ConfigureAwait(false);
	}

	/// <summary>
	/// PreHashの重複がある場合はFullHashを更新する。
	/// </summary>
	private async Task EnqueueDuplicatePreHashForFullHashAsync(CancellationToken ct) {
		await this.EnqueueFullHashUpdatesForDuplicatePreHashAsync(ct).ConfigureAwait(false);
	}

	/// <summary>
	/// 存在するメディアアイテムの中で、同一のPreHashが2件以上存在するPreHash値を抽出するサブクエリを構築する。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <returns>重複しているPreHashのクエリ</returns>
	private static IQueryable<string?> CreateDuplicatePreHashesQuery(MediaDeckDbContext db) {
		return db.MediaItems
			.Where(m => m.IsExists && m.PreHash != null)
			.GroupBy(m => m.PreHash)
			.Where(g => g.Count() >= 2)
			.Select(g => g.Key);
	}

	/// <summary>
	/// PreHashが重複しているメディアアイテムのFullHash更新をキューに追加する。
	/// FullHashが未設定、またはPreHashより古い場合に更新対象とする。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	internal async Task EnqueueFullHashUpdatesForDuplicatePreHashAsync(CancellationToken ct) {
		List<long> duplicateIds;
		await using (var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false)) {
			// PreHashが同一のレコードが2つ以上あるグループを見つけ、
			// その中でFullHashが未設定またはPreHashより古いものを抽出
			var duplicatePreHashes = CreateDuplicatePreHashesQuery(db);

			duplicateIds = await this.WhereReadable(db.MediaItems)
				.Where(m => m.IsExists &&
					m.PreHash != null &&
					duplicatePreHashes.Contains(m.PreHash) &&
					(m.FullHash == null || m.PreHashUpdatedTime > m.FullHashUpdatedTime))
				.Select(m => m.MediaItemId)
				.ToListAsync(ct).ConfigureAwait(false);
		}

		if (duplicateIds.Count > 0) {
			this.EnqueueFullHashUpdateRange(duplicateIds);
		}
	}

	/// <summary>
	/// PreHashが重複していないメディアアイテムのFullHashとFullHashUpdatedTimeをクリアする。
	/// 重複が解消されたファイルから不要なFullHashを削除する。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	internal async Task ClearFullHashForNonDuplicatePreHashAsync(CancellationToken ct) {
		await this._databaseWriteCoordinator.ExecuteAsync(async writeCt => {
			await using (var db = await this._dbFactory.CreateDbContextAsync(writeCt).ConfigureAwait(false))
			await using (var transaction = await db.Database.BeginTransactionAsync(writeCt).ConfigureAwait(false)) {
				// PreHashが重複しているグループを特定するサブクエリを構築
				var duplicatePreHashes = CreateDuplicatePreHashesQuery(db);

				// PreHashが重複していないレコードのFullHashをクリア
				await db.MediaItems
					.Where(m => m.IsExists &&
						m.PreHash != null &&
						!duplicatePreHashes.Contains(m.PreHash) &&
						m.FullHash != null)
					.ExecuteUpdateAsync(s => s
						.SetProperty(m => m.FullHash, (string?)null)
						.SetProperty(m => m.FullHashUpdatedTime, (DateTime?)null), writeCt).ConfigureAwait(false);

				await transaction.CommitAsync(writeCt).ConfigureAwait(false);
			}
		}, ct).ConfigureAwait(false);
	}

	/// <summary>
	/// 1 件のメディアアイテムのFullHashを更新する。
	/// ファイル全体をスキャンして完全なハッシュ値を計算し、データベースに保存する。
	/// 例外はワーカー側でログ出力される。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task UpdateFullHashAsync(long mediaItemId, CancellationToken ct) {
		ct.ThrowIfCancellationRequested();
		var filePath = await this.FindTargetFilePathAsync(mediaItemId, ct).ConfigureAwait(false);
		if (filePath == null) {
			return;
		}

		var startedAt = DateTime.Now;
		var fullHash = FileHashUtility.ComputeFullFileHash(filePath, ct);

		await this.UpdateColumnsAsync(mediaItemId, x => x
			.SetProperty(m => m.FullHash, fullHash)
			.SetProperty(m => m.FullHashUpdatedTime, startedAt), ct).ConfigureAwait(false);
	}

	/// <summary>
	/// PreHash更新をキャンセルし、キューをクリアする。
	/// </summary>
	public void CancelUpdate() {
		this._preHashWorker.Cancel();
	}

	/// <summary>
	/// FullHash更新をキャンセルし、キューをクリアする。
	/// </summary>
	public void CancelFullHashUpdate() {
		this._fullHashWorker.Cancel();
	}
}