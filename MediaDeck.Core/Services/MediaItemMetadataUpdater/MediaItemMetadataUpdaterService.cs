using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Models.NotificationDispatcher;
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
	private readonly CloudOnlyFilePolicy? _cloudOnlyFiles;
	private readonly BackgroundWorker<MetadataUpdateRequest> _worker;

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
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時はクラウドにしかないかどうかを確かめない）</param>
	public MediaItemMetadataUpdaterService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IMediaItemTypeService mediaItemTypeService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IMetadataKeyProvider? metadataKeyProvider = null,
		ILogger<MediaItemMetadataUpdaterService>? logger = null,
		BackgroundWorkPriorityGate? priorityGate = null,
		IPropertyValueSuggestionProvider? propertyValueSuggestionProvider = null,
		CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		this._dbFactory = dbFactory;
		this._mediaItemTypeService = mediaItemTypeService;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._metadataKeyProvider = metadataKeyProvider;
		this._propertyValueSuggestionProvider = propertyValueSuggestionProvider;
		this._cloudOnlyFiles = cloudOnlyFiles;
		// オペレーターの生成は初回の処理まで遅らせる（同時実行数 1 のため、生成後は 1 スレッドからのみ使用される）
		this._operators = new Lazy<Dictionary<MediaType, IMediaItemOperator>>(
			() => this._mediaItemTypeService.CreateMediaItemOperators().ToDictionary(x => x.TargetMediaType));
		this._worker = new BackgroundWorker<MetadataUpdateRequest>(
			"MetadataUpdate",
			(ILogger?)logger ?? NullLogger.Instance,
			this.UpdateMetadataItemAsync,
			new BackgroundWorkerOptions<MetadataUpdateRequest> {
				MaxConcurrency = BackgroundLaneSettings.MetadataConcurrency,
				Priority = BackgroundLaneSettings.MetadataPriority,
				PriorityGate = priorityGate,
				DeduplicatePendingItems = true,
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 全てのメディアアイテムをメタデータ更新キューに追加する。
	/// クラウドにしかないファイルは、ダウンロードしてよい設定の場合を除いて更新しない。
	/// </summary>
	/// <param name="ct">キャンセル・トークン</param>
	/// <returns>タスク</returns>
	public async Task EnqueueAllAsync(CancellationToken ct = default) {
		var canDownload = this._cloudOnlyFiles?.CanDownloadInBackground ?? true;
		List<long> targetIds;
		await using (var db = await this._dbFactory.CreateDbContextAsync(ct)) {
			targetIds = await db.MediaItems
				.Where(x => x.HealthStatus == FileHealthStatus.Normal && (canDownload || !x.IsCloudOnly))
				.Select(x => x.MediaItemId)
				.ToListAsync(ct);
		}

		this._worker.EnqueueRange(targetIds.Select(x => new MetadataUpdateRequest(x, canDownload)));
	}

	/// <summary>
	/// 指定されたメディアアイテムをメタデータ更新キューに追加する。
	/// 利用者がファイルを選んで頼んだ更新のため、クラウドにしかないファイルもダウンロードして更新する。
	/// </summary>
	/// <param name="ids">更新対象のIDリスト</param>
	public void Enqueue(IEnumerable<long> ids) {
		this._worker.EnqueueRange(ids.Select(x => new MetadataUpdateRequest(x, true)));
	}

	/// <summary>
	/// 1 件のメディアアイテムのメタデータを更新する。
	/// 「未読み込み」のアイテムは、サムネイルなども含めてまとめて読み込む。
	/// </summary>
	/// <param name="request">更新するメディアアイテム</param>
	/// <param name="ct">キャンセル・トークン</param>
	/// <returns>タスク</returns>
	private async Task UpdateMetadataItemAsync(MetadataUpdateRequest request, CancellationToken ct) {
		var id = request.MediaItemId;
		await using var db = await this._dbFactory.CreateDbContextAsync(ct);
		var file = await this._mediaItemTypeService.IncludeTables(db.MediaItems).FirstOrDefaultAsync(x => x.MediaItemId == id, ct);
		if (file == null) {
			return;
		}

		if (this._cloudOnlyFiles is { } cloudOnlyFiles) {
			// 記録したあとにクラウドのみになっていることがあるため、ファイルの今の状態で確かめる
			if (!request.CanDownload && cloudOnlyFiles.IsCloudOnly(file.FilePath)) {
				return;
			}
			await cloudOnlyFiles.DownloadIfCloudOnlyAsync(file.FilePath, ct);
		}

		// ファイル読み取りを伴うメタデータ抽出はロック外で行う
		if (this._operators.Value.TryGetValue(file.MediaType, out var op)) {
			if (file.HealthStatus == FileHealthStatus.NotRead) {
				if (await op.ReanalyzeMediaItemAsync(id, ct) is { } reanalyzed) {
					FileNotifications.FileReanalyzed.OnNext(reanalyzed);
				}
				this.InvalidateSuggestions();
				return;
			}
			await op.UpdateMetadata(file, ct);
		}
		ct.ThrowIfCancellationRequested();

		await this._databaseWriteCoordinator.ExecuteAsync(async writeCt => {
			await db.SaveChangesAsync(writeCt);
		}, ct);
		this.InvalidateSuggestions();
	}

	/// <summary>
	/// メタデータから作る候補の一覧を、次に使うときに作り直させる。
	/// </summary>
	private void InvalidateSuggestions() {
		this._metadataKeyProvider?.Invalidate();
		this._propertyValueSuggestionProvider?.Invalidate();
	}

	/// <summary>
	/// ワーカーに投入する項目。
	/// </summary>
	/// <param name="MediaItemId">メディアアイテムID</param>
	/// <param name="CanDownload">クラウドにしかないファイルをダウンロードしてよいかどうか</param>
	private readonly record struct MetadataUpdateRequest(long MediaItemId, bool CanDownload);
}