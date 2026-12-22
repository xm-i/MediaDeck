using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Tables.Metadata;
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
	private readonly ILogger<PropertiesDetailModel> _logger;

	/// <summary>
	/// プロパティ一覧
	/// </summary>
	public ReactiveProperty<FileProperty[]> Properties {
		get;
	} = new([]);

	/// <summary>
	/// 評価
	/// </summary>
	public ReactiveProperty<double> Rate {
		get;
	} = new();

	/// <summary>
	/// 使用回数
	/// </summary>
	public ReactiveProperty<double> UsageCount {
		get;
	} = new();

	/// <summary>
	/// 代表ファイルのパス（複数選択時は空文字）
	/// </summary>
	public ReactiveProperty<string> RepresentativeFilePath {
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
	/// <see cref="PropertiesDetailModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="metadataReader">メタデータを読み込むクラス</param>
	/// <param name="rateEditor">評価をまとめて変更するクラス</param>
	/// <param name="logger">ロガー</param>
	public PropertiesDetailModel(MediaItemMetadataReader metadataReader, MediaItemRateEditor rateEditor, ILogger<PropertiesDetailModel> logger) {
		this._metadataReader = metadataReader;
		this._rateEditor = rateEditor;
		this._logger = logger;
		this._propertyChangedSubscription.AddTo(this.CompositeDisposable);
		this.Properties.AddTo(this.CompositeDisposable);
		this.Rate.AddTo(this.CompositeDisposable);
		this.UsageCount.AddTo(this.CompositeDisposable);
		this.RepresentativeFilePath.AddTo(this.CompositeDisposable);
		this.Description.AddTo(this.CompositeDisposable);
		this.Metadata.AddTo(this.CompositeDisposable);
		this.HasReadError.AddTo(this.CompositeDisposable);
		this.ReadErrorCount.AddTo(this.CompositeDisposable);
		this.ErrorMessage.AddTo(this.CompositeDisposable);
		this._metadataTarget.AddTo(this.CompositeDisposable);

		// 読み込みの途中で選択が変わったら、前の読み込みを取り消して新しい選択だけを表示する
		this._metadataTarget
			.SubscribeAwait(this.LoadMetadataAsync, AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 対象ファイル群から各種状態を算出してプロパティを更新します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	public void Refresh(IMediaItemModel[] files) {
		if (files.Length > 0) {
			// 表示側は Properties の通知を受けて使用回数も読むため、使用回数を先に更新する
			this.UsageCount.Value = files.Average(x => x.UsageCount);
			this.Properties.Value =
				files
					.SelectMany(x => x.Properties)
					.GroupBy(x => x.Title)
					.Select(x => new FileProperty(x.Key,
						x.GroupBy(g => g.Value).Select(g => new ValueCountPair<string?>(g.Key, g.Count()))))
					.ToArray();
			this.Rate.Value = files.Average(x => x.Rate);
		} else {
			this.UsageCount.Value = 0;
			this.Properties.Value = [];
			this.Rate.Value = 0;
		}

		var errorCount = files.Count(x => x.HealthStatus == FileHealthStatus.ReadError);
		this.ReadErrorCount.Value = errorCount;
		this.HasReadError.Value = errorCount > 0;

		if (files.Length == 1) {
			this.RepresentativeFilePath.Value = files[0].FilePath;
			this.Description.Value = files[0].Description;
			this.ErrorMessage.Value = files[0].HealthStatus == FileHealthStatus.ReadError
				? (files[0].ErrorMessage ?? string.Empty)
				: string.Empty;
		} else {
			this.RepresentativeFilePath.Value = string.Empty;
			this.Description.Value = string.Empty;
			this.ErrorMessage.Value = string.Empty;
		}
		this._metadataTarget.OnNext(files.Length == 1 ? files[0].Id : null);

		this._propertyChangedSubscription.Disposable =
			files
				.Where(m => m.Changed != null)
				.Select(m => m.Changed)
				.Merge()
				.CoalesceOnCurrentContext()
				.Subscribe(_ => {
					this.Refresh(files);
				});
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