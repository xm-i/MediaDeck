using System.Threading.Tasks;

using MediaDeck.Common.Base;
using MediaDeck.Common.Objects;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

public abstract class BaseMediaItemViewModel : ViewModelBase, IMediaItemViewModel {
	protected BaseMediaItemViewModel(MediaType mediaType) : base() {
		this.MediaType = mediaType;
	}

	public virtual void Initialize(IMediaItemModel fileModel) {
		this._fileModel = fileModel;
		this._filePath = fileModel.FilePath;
		var smallUri = ToFileUri(fileModel.ThumbnailFilePath ?? FilePathConstants.NoThumbnailFilePath);
		var largeUri = ResolveLargeThumbnailUri(fileModel, null);
		this._thumbnailFilePath = new(smallUri);
		this._largeThumbnailFilePath = new(largeUri);
		this._bestThumbnailFilePath = new(largeUri ?? smallUri);
		this._exists = fileModel.Exists;
		this._properties = fileModel.Properties;
		this._thumbnailFilePath.AddTo(this.CompositeDisposable);
		this._largeThumbnailFilePath.AddTo(this.CompositeDisposable);
		this._bestThumbnailFilePath.AddTo(this.CompositeDisposable);
	}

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

	private bool? _exists;
	public bool Exists {
		get {
			return this._exists ?? throw this.CreateNotInitializedException();
		}
	}

	private Attributes<string>? _properties;
	/// <summary>
	/// プロパティ
	/// </summary>
	public Attributes<string> Properties {
		get {
			return this._properties ?? throw this.CreateNotInitializedException();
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

	public void RefreshThumbnail() {
		using (this.DisposeLock.DisposableEnterReadLock()) {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			this._thumbnailRefreshTicks = DateTime.Now.Ticks;
			var smallUri = ToFileUri(this.FileModel.ThumbnailFilePath ?? FilePathConstants.NoThumbnailFilePath, this._thumbnailRefreshTicks);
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
	/// メディアアイテムモデルから拡大表示用サムネイルの URI を解決します。
	/// 画像の場合は元ファイルを、それ以外の場合は大きいサムネイルファイルを返します。
	/// </summary>
	/// <param name="fileModel">メディアアイテムモデル。</param>
	/// <param name="refreshTicks">キャッシュバスター用タイムスタンプ。</param>
	/// <returns>利用可能な URI。存在しない場合は null。</returns>
	private static string? ResolveLargeThumbnailUri(IMediaItemModel fileModel, long? refreshTicks) {
		if (fileModel.MediaType == MediaType.Image) {
			return fileModel.Exists && !string.IsNullOrEmpty(fileModel.FilePath)
				? ToFileUri(fileModel.FilePath, refreshTicks)
				: null;
		}
		return !string.IsNullOrEmpty(fileModel.LargeThumbnailFilePath)
			? ToFileUri(fileModel.LargeThumbnailFilePath, refreshTicks)
			: null;
	}

	/// <summary>
	/// ファイルパスを安全な <c>file://</c> URI 文字列に変換します。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <param name="refreshTicks">キャッシュバスター用タイムスタンプ。</param>
	/// <returns>URI 文字列。</returns>
	private static string ToFileUri(string filePath, long? refreshTicks = null) {
		var baseUri = Uri.TryCreate(filePath, UriKind.Absolute, out var uri) && uri.IsFile
			? uri.AbsoluteUri
			: $"file:///{filePath}";
		return refreshTicks is { } ticks
			? $"{baseUri}?refresh={ticks}"
			: baseUri;
	}
}