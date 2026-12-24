using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Services.FileStatusUpdater;
using MediaDeck.Core.Services.MediaItemMetadataUpdater;
using MediaDeck.Core.Services.ThumbnailRegeneration;

namespace MediaDeck.Core.Models.Tools;

/// <summary>
/// バックグラウンドタスク管理Model。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class BackgroundTasksModel : ModelBase {
	private readonly FileStatusUpdaterService _fileStatusUpdater;
	private readonly IFileHashUpdaterService _updateFileHashBackgroundService;
	private readonly MediaItemMetadataUpdaterService _metadataUpdater;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// 再実行ボタンから呼ばれる「DB から対象を読み込んで各ワーカーへ投入する」処理を、スレッドプールで 1 つずつ実行するキュー。
	/// 各レーンの処理本体は各ワーカーが実行するため、ここで実行するのは投入までの短い処理のみ。
	/// 全件読み込みが同時に何本も走らないよう直列にしている。
	/// </summary>
	public Subject<Func<Task>> Actions {
		get;
	} = new();

	/// <summary>
	/// バックグラウンドタスク項目一覧
	/// </summary>
	public IReadOnlyList<BackgroundTaskStatusItemModel> TaskItems {
		get;
	}

	/// <summary>
	/// バックグラウンドタスク管理Modelを初期化する。
	/// </summary>
	/// <param name="fileStatusUpdater">ファイル状態更新サービス</param>
	/// <param name="updateFileHashBackgroundService">ファイルハッシュ更新サービス</param>
	/// <param name="metadataUpdater">メタデータ更新サービス</param>
	/// <param name="fileRegistrar">ファイル登録サービス</param>
	/// <param name="thumbnailRegenerationService">サムネイルを作り直すサービス</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	public BackgroundTasksModel(FileStatusUpdaterService fileStatusUpdater, IFileHashUpdaterService updateFileHashBackgroundService, MediaItemMetadataUpdaterService metadataUpdater, FileRegistrar fileRegistrar, IThumbnailRegenerationService thumbnailRegenerationService, IStringProvider stringProvider) {
		this._fileStatusUpdater = fileStatusUpdater;
		this._updateFileHashBackgroundService = updateFileHashBackgroundService;
		this._metadataUpdater = metadataUpdater;
		this._stringProvider = stringProvider;

		this.TaskItems = [
			// 再実行は実行中のものをキャンセルしてからやり直す
			BackgroundTaskStatusItemModel.FromWorker(
				this._stringProvider.GetString("BackgroundTask_UpdateFileStatus"),
				this._fileStatusUpdater,
				this._fileStatusUpdater.Restart,
				description: this._stringProvider.GetString("BackgroundTask_UpdateFileStatus_Description")),
			// ファイル登録は再実行の対象（何を登録し直すか）が無いため、再実行ボタンは出さない
			BackgroundTaskStatusItemModel.FromWorker(
				this._stringProvider.GetString("BackgroundTask_RegisterFiles"),
				fileRegistrar.Worker,
				description: this._stringProvider.GetString("BackgroundTask_RegisterFiles_Description")),
			BackgroundTaskStatusItemModel.FromWorker(
				this._stringProvider.GetString("BackgroundTask_UpdateFileHash"),
				this._updateFileHashBackgroundService.PreHashWorker,
				() => this.Actions.OnNext(() => this._updateFileHashBackgroundService.EnqueueAllHashUpdatesAsync(CancellationToken.None)),
				description: this._stringProvider.GetString("BackgroundTask_UpdateFileHash_Description")),
			BackgroundTaskStatusItemModel.FromWorker(
				this._stringProvider.GetString("BackgroundTask_UpdateFullHash"),
				this._updateFileHashBackgroundService.FullHashWorker,
				() => this.Actions.OnNext(() => this._updateFileHashBackgroundService.CheckAndEnqueueFullHashUpdatesAsync(CancellationToken.None)),
				description: this._stringProvider.GetString("BackgroundTask_UpdateFullHash_Description")),
			BackgroundTaskStatusItemModel.FromWorker(
				this._stringProvider.GetString("BackgroundTask_UpdateMetadata"),
				this._metadataUpdater.Worker,
				() => this.Actions.OnNext(() => this._metadataUpdater.EnqueueAllAsync(CancellationToken.None)),
				description: this._stringProvider.GetString("BackgroundTask_UpdateMetadata_Description")),
			// 作り直す対象と方法は一括再生成の画面で選ぶため、再実行ボタンは出さない
			BackgroundTaskStatusItemModel.FromWorker(
				this._stringProvider.GetString("BackgroundTask_RegenerateThumbnails"),
				thumbnailRegenerationService.Worker,
				description: this._stringProvider.GetString("BackgroundTask_RegenerateThumbnails_Description"),
				canOpenDetail: thumbnailRegenerationService.CurrentBatch.Select(x => x is not null)),
		];

		this.Actions.Synchronize()
			.ObserveOnThreadPool()
			.SubscribeAwait(async (action, ct) => await action().ConfigureAwait(false), AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// バックグラウンドタスクを開始する（起動時のファイル状態更新）。
	/// </summary>
	public void Start() {
		this._fileStatusUpdater.Start();
	}

	/// <summary>
	/// メタデータの更新をキューに追加する。
	/// </summary>
	/// <param name="ids">更新対象のメディアアイテムID</param>
	public void EnqueueMetadataUpdate(IEnumerable<long> ids) {
		this._metadataUpdater.Enqueue(ids);
	}
}