using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Primitives;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// プロパティ詳細（プロパティ、メタデータ、評価値、説明文）のビジネスロジックを管理するモデル。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class PropertiesDetailModel : ModelBase {
	private readonly SerialDisposable _propertyChangedSubscription = new();
	private readonly Subject<long?> _metadataTarget = new();
	private readonly MediaItemMetadataReader _metadataReader;
	private readonly MediaItemRateEditor _rateEditor;
	private readonly FilePropertyListBuilder _propertyListBuilder;
	private readonly ILogger<PropertiesDetailModel> _logger;
	private IMediaItemModel[] _currentFiles = [];

	/// <summary>
	/// 表示用のプロパティ一覧（複数選択時は要約）
	/// </summary>
	public ReactiveProperty<FileProperty[]> Properties {
		get;
	} = new([]);

	/// <summary>
	/// 評価の集計結果
	/// </summary>
	public ReactiveProperty<MediaItemRateSummary> RateSummary {
		get;
	} = new();

	/// <summary>
	/// お気に入りの集計結果
	/// </summary>
	public ReactiveProperty<MediaItemFavoriteSummary> FavoriteSummary {
		get;
	} = new();

	/// <summary>
	/// 代表ファイルのパス（複数選択時は空文字）
	/// </summary>
	public ReactiveProperty<string> RepresentativeFilePath {
		get;
	} = new(string.Empty);

	/// <summary>
	/// 代表ファイルのフォルダパス（複数選択時は空文字）
	/// </summary>
	public ReactiveProperty<string> RepresentativeDirectoryPath {
		get;
	} = new(string.Empty);

	/// <summary>
	/// 説明
	/// </summary>
	public ReactiveProperty<string> Description {
		get;
	} = new(string.Empty);

	/// <summary>
	/// メタデータ（単一選択時のみ）。一覧のモデルは持たないため、選択してから読み込みます。
	/// </summary>
	public ReactiveProperty<MediaMetadata?> Metadata {
		get;
	} = new();

	/// <summary>
	/// 読み込みエラー状態のファイルが含まれるかどうか
	/// </summary>
	public ReactiveProperty<bool> HasReadError {
		get;
	} = new(false);

	/// <summary>
	/// 読み込みエラー状態のファイル件数
	/// </summary>
	public ReactiveProperty<int> ReadErrorCount {
		get;
	} = new(0);

	/// <summary>
	/// 読み込みエラーのメッセージ（単一選択時のみ）
	/// </summary>
	public ReactiveProperty<string> ErrorMessage {
		get;
	} = new(string.Empty);

	/// <summary>
	/// クラウドのみのファイルの集計結果
	/// </summary>
	public ReactiveProperty<CloudOnlySummary> CloudOnlySummary {
		get;
	} = new();

	/// <summary>
	/// <see cref="PropertiesDetailModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="metadataReader">メタデータを読み込むクラス</param>
	/// <param name="rateEditor">評価をまとめて変更するクラス</param>
	/// <param name="propertyListBuilder">表示用のプロパティ一覧を作るクラス</param>
	/// <param name="logger">ロガー</param>
	public PropertiesDetailModel(MediaItemMetadataReader metadataReader, MediaItemRateEditor rateEditor, FilePropertyListBuilder propertyListBuilder, ILogger<PropertiesDetailModel> logger) {
		this._metadataReader = metadataReader;
		this._rateEditor = rateEditor;
		this._propertyListBuilder = propertyListBuilder;
		this._logger = logger;
		this._propertyChangedSubscription.AddTo(this.CompositeDisposable);
		this.Properties.AddTo(this.CompositeDisposable);
		this.RateSummary.AddTo(this.CompositeDisposable);
		this.FavoriteSummary.AddTo(this.CompositeDisposable);
		this.RepresentativeFilePath.AddTo(this.CompositeDisposable);
		this.RepresentativeDirectoryPath.AddTo(this.CompositeDisposable);
		this.Description.AddTo(this.CompositeDisposable);
		this.Metadata.AddTo(this.CompositeDisposable);
		this.HasReadError.AddTo(this.CompositeDisposable);
		this.ReadErrorCount.AddTo(this.CompositeDisposable);
		this.ErrorMessage.AddTo(this.CompositeDisposable);
		this.CloudOnlySummary.AddTo(this.CompositeDisposable);
		this._metadataTarget.AddTo(this.CompositeDisposable);

		// 読み込みの途中で選択が変わったら、前の読み込みを取り消して新しい選択だけを表示する
		this._metadataTarget
			.SubscribeAwait(this.LoadMetadataAsync, AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);

		// 複数選択時は個別ファイルの Changed を購読しないため、評価とお気に入りの変更はまとまり単位の通知で受ける
		FileNotifications.RatesUpdated
			.Where(this.IsPartOfMultipleSelection)
			.Subscribe(_ => this.RateSummary.Value = MediaItemRateSummary.Create(this._currentFiles))
			.AddTo(this.CompositeDisposable);
		FileNotifications.FavoritesUpdated
			.Where(this.IsPartOfMultipleSelection)
			.Subscribe(_ => this.FavoriteSummary.Value = MediaItemFavoriteSummary.Create(this._currentFiles))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 対象ファイル群から各種状態を算出してプロパティを更新します。
	/// 複数選択時は個別ファイルの変更通知を購読せず、評価・お気に入りの変更や再解析完了などのまとまり単位の通知で更新します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	public void Refresh(IMediaItemModel[] files) {
		this._currentFiles = files;
		this._propertyChangedSubscription.Disposable = files is [var single] && single.Changed is { } changed
			? changed
				.CoalesceOnCurrentContext()
				.Subscribe(_ => this.RefreshCore())
			: null;
		this.RefreshCore();
	}

	/// <summary>
	/// 現在保持している対象ファイル群から各種状態を再計算します（購読は張り直しません）。
	/// </summary>
	private void RefreshCore() {
		var files = this._currentFiles;
		this.Properties.Value = this._propertyListBuilder.Build(files);
		this.RateSummary.Value = MediaItemRateSummary.Create(files);
		this.FavoriteSummary.Value = MediaItemFavoriteSummary.Create(files);

		var errorCount = files.Count(x => x.HealthStatus == FileHealthStatus.ReadError);
		this.ReadErrorCount.Value = errorCount;
		this.HasReadError.Value = errorCount > 0;
		this.CloudOnlySummary.Value = Files.CloudOnlySummary.Create(files);

		if (files.Length == 1) {
			this.RepresentativeFilePath.Value = files[0].FilePath;
			this.RepresentativeDirectoryPath.Value = files[0].DirectoryPath ?? string.Empty;
			this.Description.Value = files[0].Description;
			this.ErrorMessage.Value = files[0].HealthStatus == FileHealthStatus.ReadError
				? (files[0].ErrorMessage ?? string.Empty)
				: string.Empty;
		} else {
			this.RepresentativeFilePath.Value = string.Empty;
			this.RepresentativeDirectoryPath.Value = string.Empty;
			this.Description.Value = string.Empty;
			this.ErrorMessage.Value = string.Empty;
		}
		this._metadataTarget.OnNext(files.Length == 1 ? files[0].Id : null);
	}

	/// <summary>
	/// 複数選択中に受けたまとまり単位の変更通知に、選択中のファイルが含まれているかどうかを判定します。
	/// </summary>
	/// <param name="updatedFiles">変更されたファイル群</param>
	/// <returns>複数選択中で、選択中のファイルが含まれている場合は <c>true</c></returns>
	private bool IsPartOfMultipleSelection(IReadOnlyCollection<IMediaItemModel> updatedFiles) {
		if (this._currentFiles.Length <= 1 || updatedFiles.Count == 0) {
			return false;
		}
		var updatedSet = new HashSet<IMediaItemModel>(updatedFiles, ReferenceEqualityComparer.Instance);
		return this._currentFiles.Any(updatedSet.Contains);
	}

	/// <summary>
	/// 選択中のファイルのメタデータを読み込んで表示に反映します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムの ID。単一選択でない場合は null</param>
	/// <param name="cancellationToken">選択が変わったときに取り消されるトークン</param>
	/// <returns>読み込みの完了を表すタスク</returns>
	private async ValueTask LoadMetadataAsync(long? mediaItemId, CancellationToken cancellationToken) {
		if (mediaItemId is not { } id) {
			this.Metadata.Value = null;
			return;
		}

		MediaMetadata? metadata = null;
		try {
			metadata = await this._metadataReader.ReadAsync(id, cancellationToken);
		} catch (Exception ex) {
			if (!cancellationToken.IsCancellationRequested) {
				this._logger.LogError(ex, "メタデータの読み込みに失敗しました。MediaItemId={MediaItemId}", id);
			}
		}
		if (cancellationToken.IsCancellationRequested) {
			return;
		}

		// 評価の変更などで読み直しても内容が同じなら、表示中の一覧を作り直さない
		if (!HasSameEntries(this.Metadata.Value, metadata)) {
			this.Metadata.Value = metadata;
		}
	}

	/// <summary>
	/// 2 つのメタデータの内容が、並び順も含めて同じかどうかを判定します。
	/// </summary>
	/// <param name="first">比較するメタデータ</param>
	/// <param name="second">比較するメタデータ</param>
	/// <returns>同じ内容の場合は <c>true</c></returns>
	private static bool HasSameEntries(MediaMetadata? first, MediaMetadata? second) {
		if (first is null || second is null) {
			return first is null && second is null;
		}
		return first.Entries.Select(x => (x.Key, x.Value)).SequenceEqual(second.Entries.Select(x => (x.Key, x.Value)));
	}

	/// <summary>
	/// 説明文を更新します。
	/// </summary>
	/// <param name="file">対象ファイル</param>
	/// <param name="description">新しい説明文</param>
	public async Task UpdateDescriptionAsync(IMediaItemModel file, string description) {
		await file.UpdateDescriptionAsync(description);
		FileNotifications.DescriptionUpdated.OnNext(Unit.Default);
	}

	/// <summary>
	/// 評価値を更新します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <param name="rate">新しい評価値</param>
	public async Task UpdateRateAsync(IMediaItemModel[] files, int rate) {
		await this._rateEditor.SetRateAsync(files, rate);
	}
}