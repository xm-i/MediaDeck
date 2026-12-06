using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

public abstract class BaseThumbnailPickerViewModel<TThumbnailPickerModel> : ViewModelBase, IThumbnailPickerViewModel
	where TThumbnailPickerModel : BaseThumbnailPickerModel {
	/// <summary>
	/// <see cref="BaseThumbnailPickerViewModel{TThumbnailPickerModel}"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">サムネイルピッカーモデル。</param>
	/// <param name="filePickerService">別画像ファイル選択サービス（このメディア種別で別画像アップロードを無効化する場合は null）。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	public BaseThumbnailPickerViewModel(TThumbnailPickerModel thumbnailPickerModel, IFilePickerService? filePickerService, ConfigModel config) {
		this._filePickerService = filePickerService;
		this._config = config;
		this.OriginalThumbnail = new BindableReactiveProperty<byte[]?>().AddTo(this.CompositeDisposable);
		this.CandidateThumbnail = new BindableReactiveProperty<byte[]?>().AddTo(this.CompositeDisposable);
		this.RecreateThumbnailCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.SaveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RecreateThumbnailCommand.SubscribeAwait(async (_, ct) => await this.RecreateThumbnailAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
		if (filePickerService is not null) {
			this.PickThumbnailFromFileCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
			this.PickThumbnailFromFileCommand.SubscribeAwait(async (_, ct) => await this.PickThumbnailFromFileAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
		} else {
			this.PickThumbnailFromFileCommand = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable).ToReactiveCommand().AddTo(this.CompositeDisposable);
		}
		this.SaveCommand.SubscribeAwait(async (_, ct) => await this.SaveAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
		this.thumbnailPickerModel = thumbnailPickerModel;
	}

	private readonly IFilePickerService? _filePickerService;
	protected readonly ConfigModel _config;

	protected IMediaItemViewModel? targetFileViewModel;
	protected TThumbnailPickerModel thumbnailPickerModel;
	/// <summary>
	/// 候補として生成された大きいサムネイルのバイナリデータ。
	/// </summary>
	protected byte[]? candidateLargeThumbnail;

	/// <summary>
	/// 対象メディアアイテムの種別を取得します。
	/// </summary>
	public MediaType MediaType {
		get;
		private set;
	} = MediaType.Unknown;

	/// <summary>
	/// 現在のサムネイル画像バイト配列を取得します。
	/// </summary>
	public BindableReactiveProperty<byte[]?> OriginalThumbnail {
		get;
	}

	/// <summary>
	/// 更新候補のサムネイル画像バイト配列を取得します。
	/// </summary>
	public BindableReactiveProperty<byte[]?> CandidateThumbnail {
		get;
	}

	/// <summary>
	/// サムネイル再生成コマンドを取得します。
	/// </summary>
	public ReactiveCommand RecreateThumbnailCommand {
		get;
	}

	/// <summary>
	/// 別画像ファイルからサムネイルを選択するコマンドを取得します。
	/// </summary>
	public ReactiveCommand PickThumbnailFromFileCommand {
		get;
	}

	/// <summary>
	/// 候補サムネイルを保存するコマンドを取得します。
	/// </summary>
	public ReactiveCommand SaveCommand {
		get;
	}

	/// <summary>
	/// サムネイル候補を再生成します。
	/// </summary>
	public abstract Task RecreateThumbnailAsync();

	/// <summary>
	/// ユーザーが選択した任意の画像ファイルを候補サムネイルとして読み込みます。
	/// 実体への保存は <see cref="SaveAsync"/> 経由で既存パイプラインに委譲します。
	/// </summary>
	protected virtual async Task PickThumbnailFromFileAsync() {
		if (this._filePickerService is null) {
			throw new NotSupportedException("Picking a thumbnail from another file is not supported for this media type.");
		}

		var bytes = await this._filePickerService.PickImageAsync();
		if (bytes is null) {
			return;
		}

		var thumbSize = (uint)this._config.ThumbnailConfig.ThumbnailSize.Value;
		uint? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
			? (uint)this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;
		var result = await Task.Run(() => ThumbnailImageUtility.CreateThumbnailsFromBytes(bytes, thumbSize, largeMaxSize));
		this.CandidateThumbnail.Value = result.Small;
		this.candidateLargeThumbnail = result.Large;
	}

	public virtual async Task SaveAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		if (this.CandidateThumbnail.Value is null) {
			return;
		}
		int? largeSize = this.candidateLargeThumbnail != null
			? this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;
		await this.thumbnailPickerModel.UpdateThumbnailAsync(
			this.targetFileViewModel.FileModel,
			this.CandidateThumbnail.Value,
			this._config.ThumbnailConfig.ThumbnailSize.Value,
			this.candidateLargeThumbnail,
			largeSize);
		this.targetFileViewModel.RefreshThumbnail();
	}

	public virtual async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		this.targetFileViewModel = fileViewModel;
		this.MediaType = fileViewModel.MediaType;
		this.CandidateThumbnail.Value = null;
		this.candidateLargeThumbnail = null;
		this.OriginalThumbnail.Value = await this.thumbnailPickerModel.LoadThumbnailAsync(fileViewModel.FileModel);
	}
}