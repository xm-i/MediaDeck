using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Video.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Video.ViewModels;

/// <summary>
/// 動画メディアアイテムのサムネイルピッカー ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class VideoThumbnailPickerViewModel : BaseThumbnailPickerViewModel<BaseThumbnailPickerModel> {
	/// <summary>
	/// <see cref="VideoThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">サムネイルピッカーモデル。</param>
	/// <param name="VideoMediaItemOperator">動画メディアアイテム操作クラス。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	public VideoThumbnailPickerViewModel(
		BaseThumbnailPickerModel thumbnailPickerModel,
		VideoMediaItemOperator VideoMediaItemOperator,
		ILogger<VideoThumbnailPickerViewModel> logger,
		IFilePickerService filePickerService,
		ConfigModel config) : base(thumbnailPickerModel, filePickerService, config) {
		this._VideoMediaItemOperator = VideoMediaItemOperator;
		this._logger = logger;
		this._updateTimeSubject = new Subject<TimeSpan>().AddTo(this.CompositeDisposable);
		this.Time = new BindableReactiveProperty<TimeSpan>().AddTo(this.CompositeDisposable);
		this.VideoFilePath = new BindableReactiveProperty<string>().AddTo(this.CompositeDisposable);
		this._updateTimeSubject.ObserveOnCurrentSynchronizationContext().Subscribe(x => this.Time.Value = x).AddTo(this.CompositeDisposable);
	}

	private readonly VideoMediaItemOperator _VideoMediaItemOperator;

	private readonly ILogger<VideoThumbnailPickerViewModel> _logger;

	private readonly Subject<TimeSpan> _updateTimeSubject;

	/// <summary>
	/// サムネイル抽出時刻を取得します。
	/// </summary>
	public BindableReactiveProperty<TimeSpan> Time {
		get;
	}

	/// <summary>
	/// 再生対象の動画ファイルパスを取得します。
	/// </summary>
	public BindableReactiveProperty<string> VideoFilePath {
		get;
	}

	public override async Task RecreateThumbnailAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		try {
			int? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
				? this._config.ThumbnailConfig.LargeThumbnailSize.Value
				: null;
			var result = await this._VideoMediaItemOperator.CreateThumbnailsAsync(
				this.targetFileViewModel.FileModel,
				this._config.ThumbnailConfig.ThumbnailSize.Value,
				largeMaxSize,
				this.Time.Value);
			this.SetCandidateThumbnails(result.Small, result.Large);
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate video thumbnail for file {FilePath}", this.targetFileViewModel.FilePath);
			this.SetCandidateThumbnails(null);
			this.HasError.Value = true;
		}
	}

	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		this.VideoFilePath.Value = fileViewModel.FilePath;
	}

	public void UpdateTime(TimeSpan time) {
		this._updateTimeSubject.OnNext(time);
	}
}