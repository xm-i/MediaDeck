using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 1 件のファイルを大きく表示するプレビューの ViewModel。詳細ビューアと内部ビューアで共通です。
/// 表示するファイル、前後のファイルへの移動、スライドショー、評価、閲覧履歴の記録を受け持ちます。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MediaPreviewViewModel : ViewModelBase {
	private readonly RateShortcutViewModel _rateShortcut;
	private readonly DetailViewHistoryRecorder _viewHistoryRecorder;
	private readonly SerialDisposable _source = new();

	/// <summary>
	/// <see cref="MediaPreviewViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="library">前後のファイルへ移動する一覧を持つ、メディアライブラリの ViewModel。</param>
	/// <param name="slideshow">スライドショーの ViewModel。</param>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。</param>
	/// <param name="viewHistoryRecorder">表示したファイルを履歴に記録するクラス。</param>
	public MediaPreviewViewModel(MediaContentLibraryViewModel library, SlideshowViewModel slideshow, RateShortcutViewModel rateShortcut, DetailViewHistoryRecorder viewHistoryRecorder) {
		this.Library = library;
		this._rateShortcut = rateShortcut;
		this._viewHistoryRecorder = viewHistoryRecorder;
		this.Slideshow = slideshow.AddTo(this.CompositeDisposable);
		this.SelectedFile = new BindableReactiveProperty<IMediaItemViewModel?>(null).AddTo(this.CompositeDisposable);
		this.IsActive = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._source.AddTo(this.CompositeDisposable);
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