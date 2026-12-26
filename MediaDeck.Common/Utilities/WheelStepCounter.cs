namespace MediaDeck.Common.Utilities;

/// <summary>
/// マウスホイールの回転を数え、1 ノッチ分たまるごとに 1 つ進めるカウンター。
/// </summary>
/// <remarks>
/// タッチパッドなどは 1 ノッチより細かい回転を続けて送るため、1 ノッチに満たない分を次の回転に足します。
/// </remarks>
/// <param name="timeProvider">操作の途切れを判定するための時計。省略した場合はシステムの時計。</param>
public sealed class WheelStepCounter(TimeProvider? timeProvider = null) {
	/// <summary>1 ノッチ分の回転量</summary>
	private const int DeltaPerNotch = 120;

	/// <summary>これより長く回転が届かなければ、別の操作とみなす時間</summary>
	private static readonly TimeSpan PauseInterval = TimeSpan.FromMilliseconds(300);

	private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

	/// <summary>1 ノッチに満たない分の回転量</summary>
	private int _remainder;

	/// <summary>最後に回転が届いた日時</summary>
	private DateTimeOffset _lastTime = DateTimeOffset.MinValue;

	/// <summary>操作が途切れるまで回転を数えないかどうか</summary>
	private bool _isIgnoring;

	/// <summary>
	/// 回転を加え、進める数を求めます。
	/// </summary>
	/// <param name="delta">回転量。下（手前）へ回した場合は負の値です。</param>
	/// <returns>進める数。下へ回した場合は正、上へ回した場合は負の値です。1 ノッチ分たまっていない場合は 0 です。</returns>
	public int Add(int delta) {
		this.BeginOrContinue();
		if (this._isIgnoring) {
			return 0;
		}
		// 逆に回し始めたら、それまでの端数は捨てる
		if (this._remainder * delta < 0) {
			this._remainder = 0;
		}
		this._remainder += delta;
		var notches = this._remainder / DeltaPerNotch;
		this._remainder %= DeltaPerNotch;
		return -notches;
	}

	/// <summary>
	/// 回転を別の用途（スクロールなど）に使ったときに呼び出し、操作が途切れるまで数えないようにします。
	/// 端までスクロールした勢いで、続けて進んでしまうのを防ぎます。
	/// </summary>
	public void IgnoreUntilPause() {
		this.BeginOrContinue();
		this._remainder = 0;
		this._isIgnoring = true;
	}

	/// <summary>
	/// 1 ノッチに満たない分の回転を捨てます。
	/// </summary>
	public void Reset() {
		this._remainder = 0;
	}

	/// <summary>
	/// 前の回転から時間が空いていれば、新しい操作として数え始めます。
	/// </summary>
	private void BeginOrContinue() {
		var now = this._timeProvider.GetUtcNow();
		if (now - this._lastTime > PauseInterval) {
			this._remainder = 0;
			this._isIgnoring = false;
		}
		this._lastTime = now;
	}
}