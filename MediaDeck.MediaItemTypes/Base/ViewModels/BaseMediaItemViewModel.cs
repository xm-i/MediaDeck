using System.IO;
using System.Threading.Tasks;

using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

public abstract class BaseMediaItemViewModel : ViewModelBase, IMediaItemViewModel {
	protected BaseMediaItemViewModel(MediaType mediaType) : base() {
		this.MediaType = mediaType;
	}

	public virtual void Initialize(IMediaItemModel fileModel) {
		this._fileModel = fileModel;
		this._filePath = fileModel.FilePath;
		var smallUri = FileUriUtility.ToFileUri(fileModel.ThumbnailFilePath ?? FilePathConstants.NoThumbnailFilePath);
		var largeUri = ResolveLargeThumbnailUri(fileModel, null);
		this._thumbnailFilePath = new(smallUri);
		this._largeThumbnailFilePath = new(largeUri);
		this._bestThumbnailFilePath = new(largeUri ?? smallUri);
		this._isMissingOverlayVisible = new(!fileModel.Exists);
		this._isReadErrorOverlayVisible = new(fileModel.Exists && fileModel.HealthStatus == FileHealthStatus.ReadError);
		this._resolution = new(fileModel.Resolution);
		this._fileSize = new(fileModel.FileSize);
		this._creationTime = new(fileModel.CreationTime);
		this._displayTime = new(ResolveDisplayTime(fileModel));
		this._rate = new(fileModel.Rate);
		this._isFavorite = new(fileModel.IsFavorite);
		this._thumbnailSnapshot = CreateThumbnailSnapshot(fileModel);
		this._thumbnailFilePath.AddTo(this.CompositeDisposable);
		this._largeThumbnailFilePath.AddTo(this.CompositeDisposable);
		this._bestThumbnailFilePath.AddTo(this.CompositeDisposable);
		this._isMissingOverlayVisible.AddTo(this.CompositeDisposable);
		this._isReadErrorOverlayVisible.AddTo(this.CompositeDisposable);
		this._resolution.AddTo(this.CompositeDisposable);
		this._fileSize.AddTo(this.CompositeDisposable);
		this._creationTime.AddTo(this.CompositeDisposable);
		this._displayTime.AddTo(this.CompositeDisposable);
		this._rate.AddTo(this.CompositeDisposable);
		this._isFavorite.AddTo(this.CompositeDisposable);

		fileModel.Changed?.Subscribe(_ => this.OnModelChanged())
				.AddTo(this.CompositeDisposable);
		fileModel.ThumbnailChanged?.Subscribe(_ => this.OnThumbnailChanged())
				.AddTo(this.CompositeDisposable);
	}

	private readonly record struct ThumbnailSnapshot(
		string? ThumbnailFilePath,
		string? LargeThumbnailFilePath,
		int ThumbnailRevision,
		bool Exists,
		FileHealthStatus HealthStatus,
		DateTime ModifiedTime,
		long FileSize);

	private ThumbnailSnapshot _thumbnailSnapshot;

	private InvalidOperationException CreateNotInitializedException() {
		return new($"{this.GetType().Name} is not initialized.");
	}

	private long _thumbnailRefreshTicks = 0;

	private IMediaItemModel? _fileModel;
	public IMediaItemModel FileModel {
		get {
			return this._fileModel ?? throw this.CreateNotInitializedException();
		}
	}

	private string? _filePath;
	public string FilePath {
		get {
			return this._filePath ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _thumbnailFilePath;
	public BindableReactiveProperty<string> ThumbnailFilePath {
		get {
			return this._thumbnailFilePath ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string?>? _largeThumbnailFilePath;
	/// <inheritdoc />
	public BindableReactiveProperty<string?> LargeThumbnailFilePath {
		get {
			return this._largeThumbnailFilePath ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _bestThumbnailFilePath;
	/// <inheritdoc />
	public BindableReactiveProperty<string> BestThumbnailFilePath {
		get {
			return this._bestThumbnailFilePath ?? throw this.CreateNotInitializedException();
		}
	}

	public bool Exists {
		get {
			return this.FileModel.Exists;
		}
	}

	/// <inheritdoc />
	public FileHealthStatus HealthStatus {
		get {
			return this.FileModel.HealthStatus;
		}
	}

	/// <inheritdoc />
	public string? ErrorMessage {
		get {
			return this.FileModel.ErrorMessage;
		}
	}

	/// <inheritdoc />
	public bool HasReadError {
		get {
			return this.HealthStatus == FileHealthStatus.ReadError;
		}
	}

	/// <inheritdoc />
	public bool ShowReadErrorOverlay {
		get {
			return this.Exists && this.HasReadError;
		}
	}

	private BindableReactiveProperty<bool>? _isMissingOverlayVisible;
	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsMissingOverlayVisible {
		get {
			return this._isMissingOverlayVisible ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isReadErrorOverlayVisible;
	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsReadErrorOverlayVisible {
		get {
			return this._isReadErrorOverlayVisible ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<ComparableSize?>? _resolution;
	/// <inheritdoc />
	public BindableReactiveProperty<ComparableSize?> Resolution {
		get {
			return this._resolution ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<long>? _fileSize;
	/// <inheritdoc />
	public BindableReactiveProperty<long> FileSize {
		get {
			return this._fileSize ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<DateTime>? _creationTime;
	/// <inheritdoc />
	public BindableReactiveProperty<DateTime> CreationTime {
		get {
			return this._creationTime ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<DateTime>? _displayTime;
	/// <inheritdoc />
	public BindableReactiveProperty<DateTime> DisplayTime {
		get {
			return this._displayTime ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<int>? _rate;
	/// <inheritdoc />
	public BindableReactiveProperty<int> Rate {
		get {
			return this._rate ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isFavorite;
	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsFavorite {
		get {
			return this._isFavorite ?? throw this.CreateNotInitializedException();
		}
	}

	public MediaType MediaType {
		get;
		private set;
	}

	public ILocation? Location {
		get {
			// 地図で位置情報を手動で設定するとモデル側が書き換わるため、常にモデルの値を返す
			return this._fileModel?.Location;
		}
	}

	public virtual async Task ExecuteFileAsync() {
		await this.FileModel.ExecuteFileAsync();
	}

	public virtual async Task ExecuteFileAsync(IExecutionProgramObjectModel program) {
		await this.FileModel.ExecuteFileAsync(program);
	}

	/// <inheritdoc />
	public virtual async Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition) {
		await this.FileModel.ExecuteFileAsync(program, startPosition);
	}

	/// <summary>
	/// モデルの変更通知を受信した際に、公開しているリアクティブプロパティおよびサムネイルを同期更新します。
	/// </summary>
	protected virtual void OnModelChanged() {
		if (this.DisposeState != DisposeState.NotDisposed || this._fileModel is null) {
			return;
		}
		var model = this._fileModel;
		if (!this.IsMissingOverlayVisible.IsCompletedOrDisposed) {
			this.IsMissingOverlayVisible.Value = !model.Exists;
		}
		if (!this.IsReadErrorOverlayVisible.IsCompletedOrDisposed) {
			this.IsReadErrorOverlayVisible.Value = model.Exists && model.HealthStatus == FileHealthStatus.ReadError;
		}
		if (!this.Resolution.IsCompletedOrDisposed) {
			this.Resolution.Value = model.Resolution;
		}
		if (!this.FileSize.IsCompletedOrDisposed) {
			this.FileSize.Value = model.FileSize;
		}
		if (!this.CreationTime.IsCompletedOrDisposed) {
			this.CreationTime.Value = model.CreationTime;
		}
		if (!this.DisplayTime.IsCompletedOrDisposed) {
			this.DisplayTime.Value = ResolveDisplayTime(model);
		}
		if (!this.Rate.IsCompletedOrDisposed) {
			this.Rate.Value = model.Rate;
		}
		if (!this.IsFavorite.IsCompletedOrDisposed) {
			this.IsFavorite.Value = model.IsFavorite;
		}

		var nextSnapshot = CreateThumbnailSnapshot(model);
		if (nextSnapshot != this._thumbnailSnapshot) {
			this._thumbnailSnapshot = nextSnapshot;
			this.RefreshThumbnail();
		}
	}

	/// <summary>
	/// モデルのサムネイル変更通知を受信した際に、サムネイルスナップショットを更新して表示をリフレッシュします。
	/// </summary>
	protected virtual void OnThumbnailChanged() {
		if (this.DisposeState != DisposeState.NotDisposed || this._fileModel is null) {
			return;
		}
		var nextSnapshot = CreateThumbnailSnapshot(this._fileModel);
		if (nextSnapshot != this._thumbnailSnapshot) {
			this._thumbnailSnapshot = nextSnapshot;
			this.RefreshThumbnail();
		}
	}

	private static ThumbnailSnapshot CreateThumbnailSnapshot(IMediaItemModel fileModel) {
		return new ThumbnailSnapshot(
			fileModel.ThumbnailFilePath,
			fileModel.LargeThumbnailFilePath,
			fileModel.ThumbnailRevision,
			fileModel.Exists,
			fileModel.HealthStatus,
			fileModel.ModifiedTime,
			fileModel.FileSize);
	}

	public void RefreshThumbnail() {
		using (this.DisposeLock.DisposableEnterReadLock()) {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			this._thumbnailRefreshTicks = DateTime.Now.Ticks;
			var smallUri = FileUriUtility.ToFileUri(this.FileModel.ThumbnailFilePath ?? FilePathConstants.NoThumbnailFilePath, this._thumbnailRefreshTicks);
			var largeUri = ResolveLargeThumbnailUri(this.FileModel, this._thumbnailRefreshTicks);
			if (!this.LargeThumbnailFilePath.IsCompletedOrDisposed) {
				this.LargeThumbnailFilePath.Value = largeUri;
			}
			if (!this.ThumbnailFilePath.IsCompletedOrDisposed) {
				this.ThumbnailFilePath.Value = smallUri;
			}
			if (!this.BestThumbnailFilePath.IsCompletedOrDisposed) {
				this.BestThumbnailFilePath.Value = largeUri ?? smallUri;
			}
		}
	}

	/// <summary>
	/// 情報表示用の日時を解決します。撮影日時が設定されている場合は撮影日時を優先し、
	/// 無い場合はファイルの作成日時を返します。
	/// </summary>
	/// <param name="fileModel">メディアアイテムモデル。</param>
	/// <returns>表示用の日時。</returns>
	private static DateTime ResolveDisplayTime(IMediaItemModel fileModel) {
		if (fileModel.TakenTime is { } takenTime && takenTime != default) {
			return takenTime;
		}
		return fileModel.CreationTime;
	}

	/// <summary>
	/// メディアアイテムモデルから拡大表示用サムネイルの URI を解決します。
	/// 画像の場合は元ファイルを、それ以外の場合は大きいサムネイルファイルを返します。
	/// </summary>
	/// <param name="fileModel">メディアアイテムモデル。</param>
	/// <param name="refreshTicks">キャッシュバスター用タイムスタンプ。</param>
	/// <returns>利用可能な URI。存在しない場合は null。</returns>
	private static string? ResolveLargeThumbnailUri(IMediaItemModel fileModel, long? refreshTicks) {
		if (fileModel.HealthStatus == FileHealthStatus.ReadError) {
			return null;
		}
		if (fileModel.MediaType == MediaType.Image) {
			return fileModel.Exists && !string.IsNullOrEmpty(fileModel.FilePath)
				? FileUriUtility.ToFileUri(fileModel.FilePath, refreshTicks)
				: null;
		}
		return !string.IsNullOrEmpty(fileModel.LargeThumbnailFilePath)
			? FileUriUtility.ToFileUri(fileModel.LargeThumbnailFilePath, refreshTicks)
			: null;
	}

	/// <summary>
	/// ファイル名を返します。一覧の項目としてスクリーンリーダーに読み上げられます。
	/// </summary>
	/// <returns>ファイル名。</returns>
	public override string ToString() {
		return this._filePath is { } path ? Path.GetFileName(path) : string.Empty;
	}
}