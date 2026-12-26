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
		this._updateTimeSubject.ObserveOnCurrentSynchronizationContext().Subscribe(this.ApplyTimeFromPlayer).AddTo(this.CompositeDisposable);
		this.SeekRequested = this.Time.Where(_ => !this._isApplyingTimeFromPlayer);
	}

	/// <summary>
	/// プレイヤーから届いた再生位置を <see cref="Time"/> に反映している間は true。
	/// </summary>
	private bool _isApplyingTimeFromPlayer;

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
	/// プレイヤーをシークすべき再生位置の変化を取得します。
	/// 入力欄や読み込み時の初期位置など、プレイヤー以外による <see cref="Time"/> の変化だけを流します。
	/// プレイヤー自身の再生位置の通知をシークとして送り返すと、開いている途中の 0 秒の通知で目標位置が上書きされるためです。
	/// </summary>
	public Observable<TimeSpan> SeekRequested {
		get;
	}

	/// <summary>
	/// 再生対象の動画ファイルパスを取得します。
	/// </summary>
	public BindableReactiveProperty<string> VideoFilePath {
		get;
	}

	/// <inheritdoc />
	public override async Task RecreateThumbnailAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		try {
			int? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
				? this._config.ThumbnailConfig.LargeThumbnailSize.Value
				: null;
			var time = this.Time.Value;
			var result = await this._VideoMediaItemOperator.CreateThumbnailsAsync(
				this.targetFileViewModel.FileModel,
				this._config.ThumbnailConfig.ThumbnailSize.Value,
				largeMaxSize,
				time);
			this.SetCandidateThumbnails(result.Small, result.Large, result.ThumbnailTime ?? time.TotalSeconds);
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate video thumbnail for file {FilePath}", this.targetFileViewModel.FilePath);
			this.SetCandidateThumbnails(null);
			this.HasError.Value = true;
		}
	}

	/// <summary>
	/// 対象の動画を読み込み、記録済みのサムネイルの再生位置があればその位置を初期位置にします。
	/// </summary>
	/// <param name="fileViewModel">対象メディアアイテムの ViewModel。</param>
	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		// 先に動画を開き始めてから初期位置を設定する（開いている途中のシークは開き終えてから反映される）
		this.VideoFilePath.Value = fileViewModel.FilePath;
		this.Time.Value = fileViewModel.FileModel.ThumbnailTime is { } seconds && double.IsFinite(seconds) && seconds >= 0
			? TimeSpan.FromSeconds(seconds)
			: TimeSpan.Zero;
	}

	/// <summary>
	/// プレイヤーから届いた再生位置を <see cref="Time"/> に反映します。この変化は <see cref="SeekRequested"/> には流しません。
	/// </summary>
	/// <param name="time">プレイヤーの再生位置。</param>
	private void ApplyTimeFromPlayer(TimeSpan time) {
		this._isApplyingTimeFromPlayer = true;
		try {
			this.Time.Value = time;
		} finally {
			this._isApplyingTimeFromPlayer = false;
		}
	}

	/// <summary>
	/// プレイヤーの再生位置の変化を受け取ります。どのスレッドから呼んでもよく、UI スレッドで <see cref="Time"/> に反映します。
	/// </summary>
	/// <param name="time">プレイヤーの再生位置。</param>
	public void UpdateTime(TimeSpan time) {
		this._updateTimeSubject.OnNext(time);
	}
}