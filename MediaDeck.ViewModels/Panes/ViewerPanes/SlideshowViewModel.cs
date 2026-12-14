using MediaDeck.Common.Base;
using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアのスライドショーの ViewModel。
/// 再生中・一時停止の状態と、表示間隔・ランダム再生の設定（アプリ状態に保存）を持ち、次へ進む時刻を知らせます。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class SlideshowViewModel : ViewModelBase {
	/// <summary>
	/// 表示間隔の最小秒数。
	/// </summary>
	public const int MinIntervalSeconds = 1;

	/// <summary>
	/// 表示間隔の最大秒数。
	/// </summary>
	public const int MaxIntervalSeconds = 600;

	private readonly Subject<Unit> _advanceRequested = new();

	/// <summary>
	/// <see cref="SlideshowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appState">表示間隔とランダム再生の設定を保存するアプリ状態。</param>
	public SlideshowViewModel(AppStateModel appState) {
		this._advanceRequested.AddTo(this.CompositeDisposable);
		this.IsRunning = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsPaused = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IntervalSeconds = new BindableReactiveProperty<double>(NormalizeInterval(appState.SlideshowIntervalSeconds.Value)).AddTo(this.CompositeDisposable);
		this.IsRandom = new BindableReactiveProperty<bool>(appState.SlideshowIsRandom.Value).AddTo(this.CompositeDisposable);

		// 画面で変えた値はアプリ状態に保存する
		this.IntervalSeconds
			.Subscribe(x => appState.SlideshowIntervalSeconds.Value = NormalizeInterval(x))
			.AddTo(this.CompositeDisposable);
		this.IsRandom
			.Subscribe(x => appState.SlideshowIsRandom.Value = x)
			.AddTo(this.CompositeDisposable);

		// 再生中かつ一時停止していない間だけ、表示間隔ごとに次へ進む。間隔を変えたらそこから数え直す
		this.IsRunning
			.CombineLatest(this.IsPaused, this.IntervalSeconds, (running, paused, seconds) => running && !paused ? NormalizeInterval(seconds) : 0)
			.DistinctUntilChanged()
			.Select(seconds => seconds > 0
				? Observable.Interval(TimeSpan.FromSeconds(seconds)).Select(_ => Unit.Default)
				: Observable.Empty<Unit>())
			.Switch()
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this._advanceRequested.OnNext(Unit.Default))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// スライドショーを再生中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsRunning {
		get;
	}

	/// <summary>
	/// 一時停止中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsPaused {
		get;
	}

	/// <summary>
	/// 次のファイルへ進むまでの秒数を取得します。
	/// </summary>
	public BindableReactiveProperty<double> IntervalSeconds {
		get;
	}

	/// <summary>
	/// ランダムな順番で表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsRandom {
		get;
	}

	/// <summary>
	/// 次のファイルへ進む時刻になったことを通知します。
	/// </summary>
	public Observable<Unit> AdvanceRequested {
		get {
			return this._advanceRequested;
		}
	}

	/// <summary>
	/// スライドショーを始めます。
	/// </summary>
	public void Start() {
		this.IsPaused.Value = false;
		this.IsRunning.Value = true;
	}

	/// <summary>
	/// スライドショーを終えます。
	/// </summary>
	public void Stop() {
		this.IsRunning.Value = false;
		this.IsPaused.Value = false;
	}

	/// <summary>
	/// 一時停止と再開を切り替えます。
	/// </summary>
	public void TogglePause() {
		if (this.IsRunning.Value) {
			this.IsPaused.Value = !this.IsPaused.Value;
		}
	}

	/// <summary>
	/// 次に表示するファイルの位置を返します。順番どおりのときは最後の次は先頭に戻ります。
	/// </summary>
	/// <param name="currentIndex">今のファイルの位置。選択がない場合は -1。</param>
	/// <param name="count">ファイル数。</param>
	/// <param name="isRandom">ランダムな順番にするかどうか。</param>
	/// <param name="random">乱数。</param>
	/// <returns>次の位置。ファイルがない場合は -1。</returns>
	public static int GetNextIndex(int currentIndex, int count, bool isRandom, Random random) {
		if (count <= 0) {
			return -1;
		}
		if (!isRandom || count == 1) {
			return currentIndex < 0 ? 0 : (currentIndex + 1) % count;
		}
		// 今と同じファイルは選ばない
		var next = random.Next(count - 1);
		return currentIndex >= 0 && next >= currentIndex ? next + 1 : next;
	}

	/// <summary>
	/// 表示間隔を許される範囲の整数秒に丸めます。
	/// </summary>
	/// <param name="seconds">秒数。</param>
	/// <returns>丸めた秒数。</returns>
	public static int NormalizeInterval(double seconds) {
		if (double.IsNaN(seconds)) {
			return MinIntervalSeconds;
		}
		return (int)Math.Clamp(Math.Round(seconds), MinIntervalSeconds, MaxIntervalSeconds);
	}
}