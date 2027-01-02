using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 1 件のファイルを大きく表示するプレビューの ViewModel。詳細ビューアと内部ビューアで共通です。
/// 表示するファイル、前後のファイルへの移動、スライドショー、動画の再生が終わったあとの動き、PDF・アーカイブを最後まで見たあとの移動、評価、閲覧履歴の記録を受け持ちます。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MediaPreviewViewModel : ViewModelBase {
	/// <summary>
	/// 自動で移った動画を続けて開けなかったときに、次へ進むのをやめる本数。
	/// 外付けドライブが外れたときなどに、すべての動画を試してエラーを出し続けないようにする。
	/// </summary>
	public const int MaxConsecutiveOpenFailures = 3;

	private readonly RateShortcutViewModel _rateShortcut;
	private readonly DetailViewHistoryRecorder _viewHistoryRecorder;
	private readonly UiConfigModel _uiConfig;
	private readonly SerialDisposable _source = new();
	private IMediaItemViewModel? _autoPlayedFile;
	private int _openFailureCount;

	/// <summary>
	/// <see cref="MediaPreviewViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="library">前後のファイルへ移動する一覧を持つ、メディアライブラリの ViewModel。</param>
	/// <param name="slideshow">スライドショーの ViewModel。</param>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。</param>
	/// <param name="viewHistoryRecorder">表示したファイルを履歴に記録するクラス。</param>
	/// <param name="uiConfig">UI 設定。動画の再生が終わったあとの動きに使います。</param>
	/// <param name="pageInfo">表示中のページの情報の ViewModel。</param>
	public MediaPreviewViewModel(MediaContentLibraryViewModel library, SlideshowViewModel slideshow, RateShortcutViewModel rateShortcut, DetailViewHistoryRecorder viewHistoryRecorder, UiConfigModel uiConfig, PreviewPageInfoViewModel pageInfo) {
		this.Library = library;
		this._rateShortcut = rateShortcut;
		this._viewHistoryRecorder = viewHistoryRecorder;
		this._uiConfig = uiConfig;
		this.Slideshow = slideshow.AddTo(this.CompositeDisposable);
		this.PageInfo = pageInfo.AddTo(this.CompositeDisposable);
		this.SelectedFile = new BindableReactiveProperty<IMediaItemViewModel?>(null).AddTo(this.CompositeDisposable);
		this.IsActive = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._source.AddTo(this.CompositeDisposable);
		this.SelectedFile
			.Subscribe(file => this.PageInfo.IsAvailable.Value = file?.MediaType == MediaType.Archive)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 前後のファイルへ移動する一覧を持つ、メディアライブラリの ViewModel を取得します。
	/// </summary>
	public MediaContentLibraryViewModel Library {
		get;
	}

	/// <summary>
	/// スライドショーの ViewModel を取得します。
	/// </summary>
	public SlideshowViewModel Slideshow {
		get;
	}

	/// <summary>
	/// 表示中のページ（アーカイブ内のファイル）の情報の ViewModel を取得します。
	/// </summary>
	public PreviewPageInfoViewModel PageInfo {
		get;
	}

	/// <summary>
	/// 表示しているファイルを取得します。表示していない場合は <c>null</c> です。
	/// </summary>
	public BindableReactiveProperty<IMediaItemViewModel?> SelectedFile {
		get;
	}

	/// <summary>
	/// 表示とキー操作を受け付けるかどうかを取得します。別のビューアを上に重ねている間は <c>false</c> です。
	/// </summary>
	public BindableReactiveProperty<bool> IsActive {
		get;
	}

	/// <summary>
	/// 全画面表示やスライドショーを始められるかどうかを取得します。
	/// </summary>
	public bool CanOperate {
		get {
			return this.IsActive.Value && (this.SelectedFile.Value is not null || this.Library.Files.Count > 0);
		}
	}

	/// <summary>
	/// 表示するファイルの元を設定します。受け付けない間はファイルを外し、動画の再生などを止めます。
	/// </summary>
	/// <param name="file">表示するファイル。</param>
	/// <param name="isActive">表示とキー操作を受け付けるかどうか。</param>
	public void SetSource(Observable<IMediaItemViewModel?> file, Observable<bool> isActive) {
		this._source.Disposable = isActive
			.CombineLatest(file, (active, current) => (IsActive: active, File: active ? current : null))
			.Subscribe(x => {
				if (!ReferenceEquals(x.File, this._autoPlayedFile)) {
					this._autoPlayedFile = null;
				}
				this.IsActive.Value = x.IsActive;
				this.SelectedFile.Value = x.File;
			});
	}

	/// <summary>
	/// 一覧の並びで前後のファイルへ移ります。端より先へは移りません。
	/// 一覧にないファイル（閲覧履歴から開いたものなど）を表示している間は、前後がないため何もしません。
	/// </summary>
	/// <param name="steps">移る数（正: 次へ、負: 前へ）。</param>
	public void MoveSelection(int steps) {
		var count = this.Library.Files.Count;
		if (steps == 0 || count == 0) {
			return;
		}
		var currentIndex = this.GetCurrentIndex();
		if (currentIndex >= 0) {
			this.SelectAt(Math.Clamp(currentIndex + steps, 0, count - 1));
		} else if (this.SelectedFile.Value is null) {
			this.SelectAt(steps > 0 ? 0 : count - 1);
		}
	}

	/// <summary>
	/// スライドショーで次のファイルへ進みます。ランダム再生のときは今と別のファイルを選びます。
	/// </summary>
	/// <param name="random">乱数。</param>
	/// <returns>別のファイルに進んだ場合は <c>true</c>。</returns>
	public bool AdvanceSlideshow(Random random) {
		if (!this.IsActive.Value || !this.Slideshow.IsRunning.Value) {
			return false;
		}
		var currentIndex = this.GetCurrentIndex();
		var next = SlideshowViewModel.GetNextIndex(currentIndex, this.Library.Files.Count, this.Slideshow.IsRandom.Value, random);
		if (next < 0 || next == currentIndex) {
			return false;
		}
		this.SelectAt(next);
		return true;
	}

	/// <summary>
	/// 表示中の動画の再生が終わったときに、設定に従って次に行うことを決めます。「検索結果をループ」では次の動画へ移ります。
	/// 「1 ファイルをループ」はプレイヤーが繰り返すため、ここに届くのは利用者がその動画のループを切ったときだけで、何もしません。
	/// </summary>
	/// <param name="file">再生が終わった動画。</param>
	/// <returns>ビューアが続けて行うこと。</returns>
	public VideoEndStep HandleVideoEnded(IMediaItemViewModel file) {
		this._openFailureCount = 0;
		if (!this.CanFollowVideoEndAction(file)) {
			return VideoEndStep.None;
		}
		return this._uiConfig.VideoEndAction.Value switch {
			VideoEndAction.Close => VideoEndStep.Close,
			VideoEndAction.LoopSearchResults => this.SelectNextVideo(),
			_ => VideoEndStep.None
		};
	}

	/// <summary>
	/// 表示中の動画を開けなかったときに、次に行うことを決めます。「検索結果をループ」で自動で移った動画なら、その次の動画へ移ります。
	/// 続けて <see cref="MaxConsecutiveOpenFailures"/> 本を開けなかったときは、そこで止めます。
	/// </summary>
	/// <param name="file">開けなかった動画。</param>
	/// <returns>ビューアが続けて行うこと。</returns>
	public VideoEndStep HandleVideoOpenFailed(IMediaItemViewModel file) {
		if (!ReferenceEquals(file, this._autoPlayedFile)
			|| this._uiConfig.VideoEndAction.Value != VideoEndAction.LoopSearchResults
			|| !this.CanFollowVideoEndAction(file)) {
			return VideoEndStep.None;
		}
		this._openFailureCount++;
		return this._openFailureCount < MaxConsecutiveOpenFailures ? this.SelectNextVideo() : VideoEndStep.None;
	}

	/// <summary>
	/// 一覧の並びで、表示中のファイルの次にある PDF・アーカイブを取得します。ほかの種類と、なくなったファイル、読み込めなかったファイルは飛ばします。
	/// </summary>
	/// <returns>次の PDF・アーカイブ。最後まで行った場合と、一覧にないファイル（閲覧履歴から開いたものなど）を表示している場合は <c>null</c>。</returns>
	public IMediaItemViewModel? GetNextPagedFile() {
		var nextIndex = this.GetNextPagedFileIndex();
		return nextIndex < 0 ? null : this.Library.Files[nextIndex];
	}

	/// <summary>
	/// 一覧の並びで、表示中のファイルの次にある PDF・アーカイブへ移ります。
	/// </summary>
	/// <returns>移った場合は <c>true</c>。次がない場合は <c>false</c>。</returns>
	public bool MoveToNextPagedFile() {
		var nextIndex = this.GetNextPagedFileIndex();
		if (nextIndex < 0) {
			return false;
		}
		this.SelectAt(nextIndex);
		return true;
	}

	/// <summary>
	/// 表示中のファイルを、お気に入りに追加するか、お気に入りから外します。
	/// </summary>
	/// <returns>画面に出す結果。表示中のファイルがない場合は <c>null</c>。</returns>
	public RateFeedback? ToggleFavorite() {
		return this.SelectedFile.Value is { } file ? this.Library.FavoriteToggle.ToggleByShortcut([file.FileModel]) : null;
	}

	/// <summary>
	/// 表示中のファイルに評価を付けます。設定がオンのときは、続けて次のファイルへ進みます。
	/// </summary>
	/// <param name="rate">付ける評価。</param>
	/// <returns>画面に出す結果。表示中のファイルがない場合は <c>null</c>。</returns>
	public RateFeedback? ApplyRate(int rate) {
		if (this.SelectedFile.Value is not { } file) {
			return null;
		}
		var advance = this._rateShortcut.DecideAdvance(this.GetCurrentIndex(), this.Library.Files.Count, this.Slideshow.IsRunning.Value);
		// 評価の対象を決めてから進む
		var feedback = this._rateShortcut.Apply([file], rate, advance);
		if (advance == RateAdvance.Next) {
			this.MoveSelection(1);
		}
		return feedback;
	}

	/// <summary>
	/// 表示したファイルを履歴に記録し始めます。
	/// 起動時に復元された裏のタブなど、表示していないファイルを記録しないよう、View が表示されたときに呼び出します。
	/// </summary>
	/// <returns>記録を止める <see cref="IDisposable"/>。View が表示されなくなったときに破棄します。</returns>
	public IDisposable StartRecordingViews() {
		return this._viewHistoryRecorder.Start(this.SelectedFile);
	}

	/// <summary>
	/// 再生が終わったあとの設定に従ってよいかどうかを判定します。別のファイルへ移ったあとに届いた通知と、スライドショー中は対象外です。
	/// </summary>
	/// <param name="file">再生が終わった、または開けなかった動画。</param>
	/// <returns>従ってよい場合は <c>true</c>。</returns>
	private bool CanFollowVideoEndAction(IMediaItemViewModel file) {
		return this.IsActive.Value
			&& ReferenceEquals(this.SelectedFile.Value, file)
			&& !this.Slideshow.IsRunning.Value;
	}

	/// <summary>
	/// 一覧の並びで次の動画へ移ります。最後まで行ったら先頭に戻り、動画が 1 本だけなら同じ動画のままにします。
	/// 一覧にないファイル（閲覧履歴から開いたものなど）を表示している間は、次がないため移りません。
	/// </summary>
	/// <returns>再生する動画がある場合は <see cref="VideoEndStep.Play"/>。</returns>
	private VideoEndStep SelectNextVideo() {
		var nextIndex = this.GetNextIndex(type => type == MediaType.Video, wraps: true);
		if (nextIndex < 0) {
			return VideoEndStep.None;
		}
		this.SelectAt(nextIndex);
		this._autoPlayedFile = this.SelectedFile.Value;
		return VideoEndStep.Play;
	}

	/// <summary>
	/// 表示中のファイルの次にある PDF・アーカイブの位置を取得します。先頭へは戻りません。
	/// </summary>
	/// <returns>位置。見つからない場合は -1。</returns>
	private int GetNextPagedFileIndex() {
		return this.GetNextIndex(type => type is MediaType.Pdf or MediaType.Archive, wraps: false);
	}

	/// <summary>
	/// 表示中のファイルの次にある、指定した種類のファイルの位置を取得します。ほかの種類と、なくなったファイル、読み込めなかったファイルは飛ばします。
	/// </summary>
	/// <param name="isTarget">探す種類かどうかを判定する処理。</param>
	/// <param name="wraps">最後まで行ったら先頭に戻って、表示中のファイルまで探すかどうか。</param>
	/// <returns>位置。見つからない場合と、一覧にないファイルを表示している場合は -1。</returns>
	private int GetNextIndex(Func<MediaType, bool> isTarget, bool wraps) {
		var currentIndex = this.GetCurrentIndex();
		if (currentIndex < 0) {
			return -1;
		}
		var files = this.Library.Files;
		var searchCount = wraps ? files.Count : files.Count - 1 - currentIndex;
		for (var offset = 1; offset <= searchCount; offset++) {
			var index = (currentIndex + offset) % files.Count;
			if (files[index] is { Exists: true, HasReadError: false } file && isTarget(file.MediaType)) {
				return index;
			}
		}
		return -1;
	}

	/// <summary>
	/// 表示中のファイルの、一覧の中での位置を取得します。
	/// </summary>
	/// <returns>位置。一覧にない場合と、表示していない場合は -1。</returns>
	private int GetCurrentIndex() {
		return this.SelectedFile.Value is { } file ? this.Library.Files.IndexOf(file) : -1;
	}

	/// <summary>
	/// 一覧の指定した位置のファイルを選択します。
	/// </summary>
	/// <param name="index">位置。</param>
	private void SelectAt(int index) {
		var file = this.Library.Files[index];
		if (!ReferenceEquals(this.SelectedFile.Value, file)) {
			this.Library.SelectSingleFile(file);
		}
	}
}