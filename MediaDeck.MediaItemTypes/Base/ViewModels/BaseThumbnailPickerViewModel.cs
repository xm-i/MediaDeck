using System.Threading;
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
		this.IsBusy = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsSaved = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasError = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.RecreateThumbnailCommand = this.IsBusy.Select(x => !x).ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.SaveCommand = this.CandidateThumbnail
			.CombineLatest(this.IsBusy, (candidate, isBusy) => candidate is { Length: > 0 } && !isBusy)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.RecreateThumbnailCommand.SubscribeAwait(async (_, ct) => await this.RunBusyAsync(this.RecreateThumbnailAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
		if (filePickerService is not null) {
			this.PickThumbnailFromFileCommand = this.IsBusy.Select(x => !x).ToReactiveCommand().AddTo(this.CompositeDisposable);
			this.PickThumbnailFromFileCommand.SubscribeAwait(async (_, ct) => await this.RunBusyAsync(this.PickThumbnailFromFileAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
		} else {
			this.PickThumbnailFromFileCommand = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable).ToReactiveCommand().AddTo(this.CompositeDisposable);
		}
		this.SaveCommand.SubscribeAwait(async (_, ct) => await this.RunBusyAsync(this.SaveAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
		this.thumbnailPickerModel = thumbnailPickerModel;
	}

	private readonly IFilePickerService? _filePickerService;
	protected readonly ConfigModel _config;

	protected IMediaItemViewModel? targetFileViewModel;
	protected TThumbnailPickerModel thumbnailPickerModel;
	private byte[]? _candidateSmallThumbnail;
	private byte[]? _candidateLargeThumbnail;
	private double? _candidateThumbnailTime;
	private int? _candidateThumbnailPage;
	private string? _candidateThumbnailEntry;
	private int _busyCount;

	/// <summary>
	/// 対象メディアアイテムの種別を取得します。
	/// </summary>
	public MediaType MediaType {
		get;
		private set;
	} = MediaType.Unknown;

	/// <summary>
	/// 表示用の現在のサムネイル画像バイト配列（大きいサムネイル優先）を取得します。
	/// </summary>
	public BindableReactiveProperty<byte[]?> OriginalThumbnail {
		get;
	}

	/// <summary>
	/// 表示用の更新候補サムネイル画像バイト配列（大きいサムネイル優先）を取得します。
	/// </summary>
	public BindableReactiveProperty<byte[]?> CandidateThumbnail {
		get;
	}

	/// <summary>
	/// 処理中かどうかを示すフラグを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsBusy {
		get;
	}

	/// <summary>
	/// 保存が完了したかどうかを示すフラグを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSaved {
		get;
	}

	/// <summary>
	/// 直前のサムネイルの作成または保存に失敗したかどうかを示すフラグを取得します。
	/// 失敗をログにしか残さないと、利用者には候補が消えただけに見えるため、画面に表示するために使用します。
	/// </summary>
	public BindableReactiveProperty<bool> HasError {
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
		this.SetCandidateThumbnails(result.Small, result.Large);
	}

	/// <summary>
	/// 非同期処理の実行中に <see cref="IsBusy"/> フラグを管理します。
	/// 開始時に <see cref="HasError"/> を解除し、処理が例外で終わった場合は <see cref="HasError"/> を設定して例外を再送出します。
	/// </summary>
	/// <param name="action">実行する非同期処理。</param>
	protected async Task RunBusyAsync(Func<Task> action) {
		if (Interlocked.Increment(ref this._busyCount) == 1) {
			this.IsBusy.Value = true;
		}
		this.HasError.Value = false;
		try {
			await action();
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			this.HasError.Value = true;
			throw;
		} finally {
			if (Interlocked.Decrement(ref this._busyCount) == 0) {
				this.IsBusy.Value = false;
			}
		}
	}

	/// <summary>
	/// 候補サムネイル（小・大）を整合した順序で設定します。
	/// 購読者へ通知される <see cref="CandidateThumbnail"/> より先に保存用の小・大サムネイル候補を更新することで、
	/// 通知直後の保存処理との競合を防ぎます。表示用プロパティには大きいサムネイルを優先設定します。
	/// </summary>
	/// <param name="small">小さいサムネイルのバイト配列。</param>
	/// <param name="large">大きいサムネイルのバイト配列。</param>
	/// <param name="thumbnailTime">動画のフレームから作った場合はその再生位置（秒）。外部の画像などから作った場合は null。</param>
	/// <param name="thumbnailPage">PDF のページから作った場合はそのページ番号（1 始まり）。外部の画像などから作った場合は null。</param>
	/// <param name="thumbnailEntry">アーカイブの中の画像から作った場合はそのエントリ名。外部の画像などから作った場合は null。</param>
	protected void SetCandidateThumbnails(byte[]? small, byte[]? large = null, double? thumbnailTime = null, int? thumbnailPage = null, string? thumbnailEntry = null) {
		this.IsSaved.Value = false;
		if (small is null) {
			this._candidateSmallThumbnail = null;
			this._candidateLargeThumbnail = null;
			this._candidateThumbnailTime = null;
			this._candidateThumbnailPage = null;
			this._candidateThumbnailEntry = null;
			this.CandidateThumbnail.Value = null;
			return;
		}
		this._candidateSmallThumbnail = small;
		this._candidateLargeThumbnail = large;
		this._candidateThumbnailTime = thumbnailTime;
		this._candidateThumbnailPage = thumbnailPage;
		this._candidateThumbnailEntry = thumbnailEntry;
		this.CandidateThumbnail.Value = large is { Length: > 0 } ? large : small;
	}

	/// <summary>
	/// 候補サムネイルを保存してモデルと UI を更新します。
	/// </summary>
	public virtual async Task SaveAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		var smallThumbnail = this._candidateSmallThumbnail;
		var largeThumbnail = this._candidateLargeThumbnail;
		var thumbnailTime = this._candidateThumbnailTime;
		var thumbnailPage = this._candidateThumbnailPage;
		var thumbnailEntry = this._candidateThumbnailEntry;
		if (smallThumbnail is null) {
			return;
		}
		int? largeSize = largeThumbnail != null
			? this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;
		await this.thumbnailPickerModel.UpdateThumbnailAsync(
			this.targetFileViewModel.FileModel,
			smallThumbnail,
			this._config.ThumbnailConfig.ThumbnailSize.Value,
			largeThumbnail,
			largeSize,
			thumbnailTime,
			thumbnailPage,
			thumbnailEntry);
		this.targetFileViewModel.RefreshThumbnail();
		this.OriginalThumbnail.Value = largeThumbnail is { Length: > 0 } ? largeThumbnail : smallThumbnail;
		this.IsSaved.Value = true;
	}

	/// <summary>
	/// 対象メディアアイテムのサムネイル情報を読み込みます。
	/// </summary>
	/// <param name="fileViewModel">対象メディアアイテムの ViewModel。</param>
	public virtual async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		this.targetFileViewModel = fileViewModel;
		this.MediaType = fileViewModel.MediaType;
		this.SetCandidateThumbnails(null);
		this.IsSaved.Value = false;
		this.HasError.Value = false;
		this.OriginalThumbnail.Value = await this.thumbnailPickerModel.LoadThumbnailAsync(fileViewModel.FileModel);
	}
}