namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// ページをめくれるプレビュー（アーカイブ・PDF）で、最後のページからさらに次へ進もうとしたかどうかを受け持つクラス。
/// 進もうとしたあとは「最後のページの先」にいる状態になり、戻る操作で最後のページに戻ります。
/// </summary>
/// <remarks>
/// ホイールを回し続けたりキーを押し続けたりして最後のページに着いたときは、その勢いで先へ進まないよう、操作が途切れるまで最後のページで止めます。
/// </remarks>
/// <param name="timeProvider">ホイールの途切れを判定するための時計。省略した場合はシステムの時計。</param>
public sealed class PastEndTracker(TimeProvider? timeProvider = null) {
	/// <summary>これより長くホイールの回転が届かなければ、回し直したとみなす時間。タッチパッドの慣性による回転は、これより短い間隔で届く</summary>
	private static readonly TimeSpan WheelPauseInterval = TimeSpan.FromMilliseconds(300);

	private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

	/// <summary>最後にホイールの回転が届いた日時</summary>
	private DateTimeOffset _lastWheelTime = DateTimeOffset.MinValue;

	/// <summary>今の操作（回し続けている間・押し続けている間）で最後のページに着いたかどうか</summary>
	private bool _arrivedInOperation;

	/// <summary>
	/// <see cref="IsPastEnd"/> が変わったときに発生します。
	/// </summary>
	public event EventHandler? IsPastEndChanged;

	/// <summary>
	/// 最後のページの先へ進めるようにするかどうかを取得または設定します。<c>false</c> の間は、最後のページで止まります。
	/// </summary>
	public bool IsEnabled {
		get;
		set;
	}

	/// <summary>
	/// 最後のページの先へ進もうとして、まだ戻っていないかどうかを取得します。
	/// </summary>
	public bool IsPastEnd {
		get;
		private set;
	}

	/// <summary>
	/// 新しい操作を始めたことを伝えます。キーを新しく押したときに呼び出します。
	/// </summary>
	public void BeginOperation() {
		this._arrivedInOperation = false;
	}

	/// <summary>
	/// ホイールの回転が届いたことを伝えます。前の回転から間が空いていれば、新しい操作として扱います。
	/// </summary>
	public void NotifyWheel() {
		var now = this._timeProvider.GetUtcNow();
		if (now - this._lastWheelTime > WheelPauseInterval) {
			this.BeginOperation();
		}
		this._lastWheelTime = now;
	}

	/// <summary>
	/// ページをめくる操作を、最後のページの先との行き来として扱えるかどうかを調べ、扱えるときは状態を変えます。
	/// </summary>
	/// <param name="pageIndex">今のページの位置（0 始まり）。</param>
	/// <param name="delta">進めるページ数（負なら戻す）。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <returns>この操作を受け付け、ページを動かさなくてよい場合は <c>true</c>。</returns>
	public bool TryTurn(int pageIndex, int delta, int pageCount) {
		if (this.IsPastEnd) {
			if (delta < 0) {
				this.Leave();
			}
			return true;
		}
		if (!this.IsEnabled || delta <= 0 || !IsLastPage(pageIndex, pageCount)) {
			return false;
		}
		if (!this._arrivedInOperation) {
			this.SetIsPastEnd(true);
		}
		return true;
	}

	/// <summary>
	/// めくる操作で表示するページが変わったことを伝えます。最後のページに着いたときは、今の操作が途切れるまで先へ進まないようにします。
	/// </summary>
	/// <param name="pageIndex">変わったあとのページの位置（0 始まり）。</param>
	/// <param name="pageCount">ページ数。</param>
	public void NotifyTurned(int pageIndex, int pageCount) {
		this._arrivedInOperation = IsLastPage(pageIndex, pageCount);
	}

	/// <summary>
	/// 最後のページの先から、最後のページに戻ります。
	/// </summary>
	public void Leave() {
		this.SetIsPastEnd(false);
	}

	/// <summary>
	/// 最後のページかどうかを判定します。1 ページだけのファイルでは、そのページが最後のページです。
	/// </summary>
	/// <param name="pageIndex">ページの位置（0 始まり）。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <returns>最後のページの場合は <c>true</c>。</returns>
	private static bool IsLastPage(int pageIndex, int pageCount) {
		return pageCount > 0 && pageIndex == pageCount - 1;
	}

	/// <summary>
	/// 状態を変え、変わったときだけ知らせます。
	/// </summary>
	/// <param name="value">最後のページの先にいるかどうか。</param>
	private void SetIsPastEnd(bool value) {
		if (this.IsPastEnd == value) {
			return;
		}
		this.IsPastEnd = value;
		this.IsPastEndChanged?.Invoke(this, EventArgs.Empty);
	}
}