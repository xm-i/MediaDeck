using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Services.BackgroundWorkers;
using MediaDeck.Core.Services.MetadataKeys;
using MediaDeck.Core.Services.PropertyValues;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaDeck.Core.Services.MediaItemMetadataUpdater;

/// <summary>
/// メディアアイテムのメタデータを更新するサービス。
/// </summary>
/// <remarks>
/// 更新は <see cref="BackgroundWorker{TItem}"/>（同時実行数 1、処理待ちの同一 ID は重複排除）で 1 件ずつ実行する。
/// ファイルの読み取りとメタデータ抽出は書き込みロックの外で行い、DB への保存のみ <see cref="IDatabaseWriteCoordinator"/> で直列化する。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class MediaItemMetadataUpdaterService : ServiceBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly IMetadataKeyProvider? _metadataKeyProvider;
	private readonly IPropertyValueSuggestionProvider? _propertyValueSuggestionProvider;
	private readonly Lazy<Dictionary<MediaType, IMediaItemOperator>> _operators;
	private readonly BackgroundWorker<long> _worker;

	/// <summary>
	/// メタデータ更新ワーカー
	/// </summary>
	public IBackgroundWorker Worker {
		get {
			return this._worker;
		}
	}

	/// <summary>
	/// コンストラクタ。
	/// </summary>
	/// <param name="dbFactory">DbContextファクトリ</param>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="metadataKeyProvider">メタデータキー一覧プロバイダー（省略可）</param>
	/// <param name="logger">ロガー（省略可）</param>
	/// <param name="priorityGate">優先度制御の関所（省略時は優先度制御なし）</param>
	/// <param name="propertyValueSuggestionProvider">プロパティ値サジェストプロバイダー（省略可）</param>
	public MediaItemMetadataUpdaterService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IMediaItemTypeService mediaItemTypeService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IMetadataKeyProvider? metadataKeyProvider = null,
		ILogger<MediaItemMetadataUpdaterService>? logger = null,
		BackgroundWorkPriorityGate? priorityGate = null,
		IPropertyValueSuggestionProvider? propertyValueSuggestionProvider = null) {
		this._dbFactory = dbFactory;
		this._mediaItemTypeService = mediaItemTypeService;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._metadataKeyProvider = metadataKeyProvider;
		this._propertyValueSuggestionProvider = propertyValueSuggestionProvider;
		// オペレーターの生成は初回の処理まで遅らせる（同時実行数 1 のため、生成後は 1 スレッドからのみ使用される）
		this._operators = new Lazy<Dictionary<MediaType, IMediaItemOperator>>(
			() => this._mediaItemTypeService.CreateMediaItemOperators().ToDictionary(x => x.TargetMediaType));
		this._worker = new BackgroundWorker<long>(
			"MetadataUpdate",
			(ILogger?)logger ?? NullLogger.Instance,
			this.UpdateMetadataItemAsync,
			new BackgroundWorkerOptions<long> {
				MaxConcurrency = BackgroundLaneSettings.MetadataConcurrency,
				Priority = BackgroundLaneSettings.MetadataPriority,
				PriorityGate = priorityGate,
				DeduplicatePendingItems = true,
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 全てのメディアアイテムをメタデータ更新キューに追加する。
	/// </summary>
	/// <param name="ct">キャンセル・トークン</param>
	/// <returns>タスク</returns>
	public async Task EnqueueAllAsync(CancellationToken ct = default) {
		List<long> targetIds;
		await using (var db = await this._dbFactory.CreateDbContextAsync(ct)) {
			targetIds = await db.MediaItems
				.Where(x => x.HealthStatus == FileHealthStatus.Normal)
				.Select(x => x.MediaItemId)
				.ToListAsync(ct);
		}

		this._worker.EnqueueRange(targetIds);
	}

	/// <summary>
	/// 指定されたメディアアイテムをメタデータ更新キューに追加する。
	/// </summary>
	/// <param name="ids">更新対象のIDリスト</param>
	public void Enqueue(IEnumerable<long> ids) {
		this._worker.EnqueueRange(ids);
	}

	/// <summary>
	/// 1 件のメディアアイテムのメタデータを更新する。
	/// </summary>
	/// <param name="id">メディアアイテムID</param>
	/// <param name="ct">キャンセル・トークン</param>
	/// <returns>タスク</returns>
	private async Task UpdateMetadataItemAsync(long id, CancellationToken ct) {
		await using var db = await this._dbFactory.CreateDbContextAsync(ct);
		var file = await this._mediaItemTypeService.IncludeTables(db.MediaItems).FirstOrDefaultAsync(x => x.MediaItemId == id, ct);
		if (file == null) {
			return;
		}

		// ファイル読み取りを伴うメタデータ抽出はロック外で行う
		if (this._operators.Value.TryGetValue(file.MediaType, out var op)) {
			await op.UpdateMetadata(file, ct);
		}
		ct.ThrowIfCancellationRequested();

		await this._databaseWriteCoordinator.ExecuteAsync(async writeCt => {
			await db.SaveChangesAsync(writeCt);
		}, ct);
		this._metadataKeyProvider?.Invalidate();
		this._propertyValueSuggestionProvider?.Invalidate();
	}
}