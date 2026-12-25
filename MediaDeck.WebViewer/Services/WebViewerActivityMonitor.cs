namespace MediaDeck.WebViewer.Services;

/// <summary>
/// 端末からの要求を見て、閲覧している間だけ PC が自動でスリープしないようにする監視
/// </summary>
/// <remarks>
/// 自動スリープまでの時間を定期的に数え直すだけなので、閲覧をやめると PC の設定どおりにスリープします。
/// 外部プレイヤーなど 1 つの要求で長い時間受信し続ける場合もあるため、処理中の要求がある間も数え直します。
/// </remarks>
internal sealed class WebViewerActivityMonitor : IDisposable {
	/// <summary>
	/// 自動スリープまでの時間を数え直す間隔。設定できる最短のスリープ時間（1 分）より短くする
	/// </summary>
	public static readonly TimeSpan ResetInterval = TimeSpan.FromSeconds(30);

	private readonly TimeProvider _timeProvider;
	private readonly Action _resetIdleTimer;
	private readonly ITimer _timer;
	private readonly Lock _lock = new();
	private DateTimeOffset _lastResetAt = DateTimeOffset.MinValue;
	private int _activeRequestCount;
	private bool _isKeepAwakeEnabled;

	/// <summary>
	/// <see cref="WebViewerActivityMonitor"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="timeProvider">時刻の取得元</param>
	/// <param name="resetIdleTimer">自動スリープまでの時間を数え直す処理</param>
	public WebViewerActivityMonitor(TimeProvider timeProvider, Action resetIdleTimer) {
		this._timeProvider = timeProvider;
		this._resetIdleTimer = resetIdleTimer;
		this._timer = timeProvider.CreateTimer(_ => this.ResetIdleTimerIfActive(), null, ResetInterval, ResetInterval);
	}

	/// <summary>
	/// 閲覧している間、PC を自動でスリープさせないかどうか
	/// </summary>
	public bool IsKeepAwakeEnabled {
		get {
			lock (this._lock) {
				return this._isKeepAwakeEnabled;
			}
		}
		set {
			lock (this._lock) {
				this._isKeepAwakeEnabled = value;
			}
		}
	}

	/// <summary>
	/// 閲覧の要求の処理を始めたことを記録します。
	/// </summary>
	public void BeginRequest() {
		lock (this._lock) {
			this._activeRequestCount++;
		}
		this.ResetIdleTimerIfActive();
	}

	/// <summary>
	/// 閲覧の要求の処理を終えたことを記録します。
	/// </summary>
	public void EndRequest() {
		lock (this._lock) {
			this._activeRequestCount--;
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this._timer.Dispose();
	}

	/// <summary>
	/// 処理中の要求がある場合に、前回から間隔が空いていれば自動スリープまでの時間を数え直します。
	/// </summary>
	private void ResetIdleTimerIfActive() {
		lock (this._lock) {
			var now = this._timeProvider.GetUtcNow();
			// タイマーがわずかに早く動いても飛ばさないよう、間隔の半分以上空いていれば数え直す
			if (!this._isKeepAwakeEnabled || this._activeRequestCount == 0 || now - this._lastResetAt < ResetInterval / 2) {
				return;
			}
			this._lastResetAt = now;
		}
		this._resetIdleTimer();
	}
}