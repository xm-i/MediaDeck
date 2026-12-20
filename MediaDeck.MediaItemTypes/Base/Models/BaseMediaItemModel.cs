using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Common.Objects;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.MediaItemTypes.Base.Models;

public abstract class BaseMediaItemModel : ModelBase, IMediaItemModel {
	private readonly IMediaItemTypeProvider _mediaItemTypeProvider;
	private readonly IServiceProvider _scopedServiceProvider;
	private readonly IStringProvider _stringProvider;

	protected IMediaItemOperator FileOperator {
		get;
		private set;
	}

	private readonly Subject<Unit> _changed = new();

	public Observable<Unit> Changed {
		get {
			return this._changed.AsObservable();
		}
	}

	/// <summary>
	/// BaseMediaItemModel のコンストラクタ。
	/// </summary>
	protected BaseMediaItemModel(IMediaItemOperator fileOperator, MediaType mediaType, IMediaItemTypeProvider mediaItemTypeProvider, IServiceProvider scopedServiceProvider) : base() {
		this._mediaItemTypeProvider = mediaItemTypeProvider;
		this._scopedServiceProvider = scopedServiceProvider;
		this._stringProvider = scopedServiceProvider.GetRequiredService<IStringProvider>();
		this.FileOperator = fileOperator;
		this.MediaType = mediaType;
		this._changed.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// モデルを初期化します。
	/// </summary>
	/// <param name="id">メディアアイテムID</param>
	/// <param name="filePath">ファイルパス</param>
	public virtual void Initialize(long id, string filePath) {
		this._id = id;
		this._filePath = filePath;
		this.DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty;
	}

	private InvalidOperationException CreateNotInitializedException() {
		return new($"{this.GetType().Name} is not initialized.");
	}

	public MediaType MediaType {
		get;
	}

	private long? _id;
	public long Id {
		get {
			return this._id ?? throw this.CreateNotInitializedException();
		}
	}

	private string? _filePath;
	public string FilePath {
		get {
			return this._filePath ?? throw this.CreateNotInitializedException();
		}
	}

	/// <summary>
	/// ディレクトリパス
	/// </summary>
	public string DirectoryPath {
		get;
		set;
	} = string.Empty;

	public string? ThumbnailFilePath {
		get;
		set;
	}

	public int ThumbnailSize {
		get;
		set;
	}

	/// <summary>
	/// 大きいサムネイルファイルパス
	/// </summary>
	public string? LargeThumbnailFilePath {
		get;
		set;
	}

	/// <summary>
	/// 大きいサムネイル作成サイズ（未作成の場合は null）
	/// </summary>
	public int? LargeThumbnailSize {
		get;
		set;
	}

	public bool Exists {
		get;
		set;
	}

	/// <inheritdoc />
	public FileHealthStatus HealthStatus {
		get;
		set;
	} = FileHealthStatus.Normal;

	/// <inheritdoc />
	public string? ErrorMessage {
		get;
		set;
	}

	/// <summary>
	/// 座標
	/// </summary>
	public ILocation? Location {
		get;
		set;
	}

	/// <summary>
	/// タグリスト
	/// </summary>
	public List<ITagModel> Tags {
		get;
		set;
	} = [];

	/// <summary>
	/// 解像度
	/// </summary>
	public ComparableSize? Resolution {
		get;
		set;
	}

	/// <summary>
	/// 再生時間（秒）
	/// </summary>
	public double? Duration {
		get;
		set;
	}

	/// <summary>
	/// サムネイルに使ったフレームの再生位置（秒）。動画以外、または不明な場合は <c>null</c>。
	/// </summary>
	public double? ThumbnailTime {
		get;
		set;
	}

	/// <summary>
	/// PDF のサムネイルに使ったページの番号（1 始まり）。PDF 以外、または不明な場合は <c>null</c>。
	/// </summary>
	public int? ThumbnailPage {
		get;
		set;
	}

	/// <summary>
	/// アーカイブのサムネイルに使った画像のエントリ名。アーカイブ以外、または不明な場合は <c>null</c>。
	/// </summary>
	public string? ThumbnailEntry {
		get;
		set;
	}

	/// <summary>
	/// 評価
	/// </summary>
	public int Rate {
		get;
		set;
	}

	/// <summary>
	/// 使用回数
	/// </summary>
	public int UsageCount {
		get;
		set;
	}

	/// <summary>
	/// 説明
	/// </summary>
	public string Description {
		get;
		set;
	} = "";

	/// <summary>
	/// 撮影日時（無い場合は null）
	/// </summary>
	public DateTime? TakenTime {
		get;
		set;
	}

	/// <summary>
	/// カメラのメーカー
	/// </summary>
	public string? CameraMake {
		get;
		set;
	}

	/// <summary>
	/// カメラの機種
	/// </summary>
	public string? CameraModel {
		get;
		set;
	}

	/// <summary>
	/// レンズの機種
	/// </summary>
	public string? LensModel {
		get;
		set;
	}

	/// <summary>
	/// 作成日時
	/// </summary>
	public DateTime CreationTime {
		get;
		set;
	}

	/// <summary>
	/// 編集日時
	/// </summary>
	public DateTime ModifiedTime {
		get;
		set;
	}

	/// <summary>
	/// 最終アクセス日時
	/// </summary>
	public DateTime LastAccessTime {
		get;
		set;
	}


	/// <summary>
	/// 登録日時
	/// </summary>
	public DateTime RegisteredTime {
		get;
		set;
	}

	/// <summary>
	/// ファイルサイズ
	/// </summary>
	public long FileSize {
		get;
		set;
	}

	/// <summary>
	/// プロパティ
	/// </summary>
	public virtual Attributes<string> Properties {
		get {
			var properties = new Dictionary<string, string>();
			if (this.TakenTime is { } takenTime) {
				properties.Add(this._stringProvider.GetString("Details_Property_TakenTime"), $"{takenTime}");
			}
			var camera = string.Join(' ', new[] { this.CameraMake, this.CameraModel }.Where(x => !string.IsNullOrEmpty(x)));
			if (camera.Length > 0) {
				properties.Add(this._stringProvider.GetString("Details_Property_Camera"), camera);
			}
			if (!string.IsNullOrEmpty(this.LensModel)) {
				properties.Add(this._stringProvider.GetString("Details_Property_Lens"), this.LensModel);
			}
			properties.Add(this._stringProvider.GetString("Details_Property_CreationTime"), $"{this.CreationTime}");
			properties.Add(this._stringProvider.GetString("Details_Property_ModifiedTime"), $"{this.ModifiedTime}");
			properties.Add(this._stringProvider.GetString("Details_Property_LastAccessTime"), $"{this.LastAccessTime}");
			properties.Add(this._stringProvider.GetString("Details_Property_RegisteredTime"), $"{this.RegisteredTime}");
			properties.Add(this._stringProvider.GetString("Details_Property_FileSize"), $"{StringUtility.LongToFileSize(this.FileSize)}");
			properties.Add(this._stringProvider.GetString("Details_Property_Resolution"), $"{this.Resolution?.ToString()}");
			return properties.ToAttributes();
		}
	}

	/// <summary>
	/// メタデータ
	/// </summary>
	public MediaMetadata? Metadata {
		get;
		set;
	}

	/// <summary>
	/// 追加情報
	/// </summary>
	public MediaItemAdditionalInfo? AdditionalInfo {
		get;
		set;
	}

	public async Task UpdateRateAsync(int rate) {
		await this.FileOperator.UpdateRateAsync(this.Id, rate);
		this.Rate = rate;
		this._changed.OnNext(Unit.Default);
	}

	public async Task IncrementUsageCountAsync() {
		await this.FileOperator.IncrementUsageCountAsync(this.Id);
		this.UsageCount++;
		this._changed.OnNext(Unit.Default);
	}

	public async Task UpdateDescriptionAsync(string description) {
		await this.FileOperator.UpdateDescriptionAsync(this.Id, description);
		this.Description = description;
		this._changed.OnNext(Unit.Default);
	}

	public async Task ExecuteFileAsync() {
		await this._mediaItemTypeProvider.ExecuteAsync(this.FilePath, this._scopedServiceProvider);
		await this.IncrementUsageCountAsync();
	}

	public async Task ExecuteFileAsync(IExecutionProgramObjectModel program) {
		await this._mediaItemTypeProvider.ExecuteAsync(this.FilePath, this._scopedServiceProvider, program);
		await this.IncrementUsageCountAsync();
	}

	/// <inheritdoc />
	public bool CanPassStartPosition(IExecutionProgramObjectModel program) {
		return this._mediaItemTypeProvider.CanPassStartPosition(program);
	}

	/// <inheritdoc />
	public async Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition) {
		await this._mediaItemTypeProvider.ExecuteAsync(this.FilePath, this._scopedServiceProvider, program, startPosition);
		await this.IncrementUsageCountAsync();
	}

	/// <inheritdoc />
	public void NotifyChanged() {
		if (this.DisposeState != DisposeState.NotDisposed || this._changed.IsDisposed) {
			return;
		}
		this._changed.OnNext(Unit.Default);
	}
}