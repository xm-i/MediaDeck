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
	/// <param name="random">再生位置をランダムに選ぶときの乱数（省略時は共有の乱数）。</param>
	public VideoThumbnailPickerViewModel(
		BaseThumbnailPickerModel thumbnailPickerModel,
		VideoMediaItemOperator VideoMediaItemOperator,
		ILogger<VideoThumbnailPickerViewModel> logger,
		IFilePickerService filePickerService,
		ConfigModel config,
		Random? random = null) : base(thumbnailPickerModel, filePickerService, config) {
		this._VideoMediaItemOperator = VideoMediaItemOperator;
		this._logger = logger;
		this._random = random ?? Random.Shared;
		this._updateTimeSubject = new Subject<TimeSpan>().AddTo(this.CompositeDisposable);
		this.Time = new BindableReactiveProperty<TimeSpan>().AddTo(this.CompositeDisposable);
		this.VideoFilePath = new BindableReactiveProperty<string>().AddTo(this.CompositeDisposable);
		this._updateTimeSubject.ObserveOnCurrentSynchronizationContext().Subscribe(this.ApplyTimeFromPlayer).AddTo(this.CompositeDisposable);
		this.SeekRequested = this.Time.Where(_ => !this._isApplyingTimeFromPlayer);
		this.RandomThumbnailCommand = this.IsBusy.Select(x => !x).ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.RandomThumbnailCommand.SubscribeAwait(async (_, _) => await this.RunBusyAsync(this.CreateFromRandomTimeAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// プレイヤーから届いた再生位置を <see cref="Time"/> に反映している間は true。
	/// </summary>
	private bool _isApplyingTimeFromPlayer;

	private readonly VideoMediaItemOperator _VideoMediaItemOperator;

	private readonly ILogger<VideoThumbnailPickerViewModel> _logger;

	private readonly Random _random;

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

	/// <summary>
	/// 再生位置を動画の全体からランダムに選び、そのフレームから候補サムネイルを作るコマンドを取得します。
	/// </summary>
	public ReactiveCommand RandomThumbnailCommand {
		get;
	}

	/// <inheritdoc />
	public override Task RecreateThumbnailAsync() {
		return this.CreateCandidateAsync(() => Task.FromResult(this.Time.Value));
	}

	/// <summary>
	/// 再生位置をランダムに選び、入力欄とプレイヤーをその位置に合わせて、候補サムネイルを作ります。
	/// </summary>
	private Task CreateFromRandomTimeAsync() {
		return this.CreateCandidateAsync(async () => {
			var duration = await this._VideoMediaItemOperator.GetDurationAsync(this.targetFileViewModel!.FilePath);
			var time = VideoMediaItemOperator.GetRandomThumbnailTime(duration, this._random);
			this.Time.Value = time;
			return time;
		});
	}

	/// <summary>
	/// 再生位置を求めて、そのフレームから候補サムネイルを作ります。失敗した場合は候補を消して、画面に失敗を表示します。
	/// </summary>
	/// <param name="resolveTime">再生位置を求める処理。作っている間に再生が進んでも影響を受けないよう、作り始める前に 1 回だけ呼びます。</param>
	private async Task CreateCandidateAsync(Func<Task<TimeSpan>> resolveTime) {
		if (this.targetFileViewModel is null) {
			return;
		}
		try {
			int? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
				? this._config.ThumbnailConfig.LargeThumbnailSize.Value
				: null;
			var time = await resolveTime();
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