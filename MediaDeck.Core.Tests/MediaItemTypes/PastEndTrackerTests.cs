using MediaDeck.Core.Tests.WebViewer;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="PastEndTracker"/> の単体テスト。プレビューと同じ順に呼び出し、表示するページと、最後のページの先にいるかどうかを確かめます。
/// </summary>
public sealed class PastEndTrackerTests {
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly PastEndTracker _tracker;
	private int _pageIndex;
	private int _changedCount;

	/// <summary>
	/// 時刻を進められる時計で、最後のページの先へ進めるテスト対象を準備します。
	/// </summary>
	public PastEndTrackerTests() {
		this._tracker = new PastEndTracker(this._timeProvider) { IsEnabled = true };
		this._tracker.IsPastEndChanged += (_, _) => this._changedCount++;
	}

	/// <summary>
	/// 最後のページを表示しただけでは先へ進まず、キーをもう一度押すと進み、戻る操作では最後のページのままで先から戻ることを検証します。
	/// </summary>
	[Fact]
	public void PressKey_AtLastPage_GoesPastEndAndBack() {
		this.PressKey(1, 3);
		this.PressKey(1, 3);
		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((2, false));

		this.PressKey(1, 3);
		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((2, true));

		this.PressKey(1, 3);
		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((2, true), "先にいる間は、さらに進んでも変わらない");

		this.PressKey(-1, 3);
		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((2, false));
		this._changedCount.ShouldBe(2);

		this.PressKey(-1, 3);
		this._pageIndex.ShouldBe(1);
	}

	/// <summary>
	/// 1 ページだけのファイルでは、そのページを最後のページとして扱うことを検証します。
	/// </summary>
	[Fact]
	public void PressKey_SinglePage_GoesPastEnd() {
		this.PressKey(-1, 1);
		this._tracker.IsPastEnd.ShouldBeFalse();

		this.PressKey(1, 1);

		this._tracker.IsPastEnd.ShouldBeTrue();
	}

	/// <summary>
	/// ページがないとき（読み込めなかったファイル）は、先へ進まないことを検証します。
	/// </summary>
	[Fact]
	public void TryTurn_NoPages_IsNotAccepted() {
		this._tracker.TryTurn(0, 1, 0).ShouldBeFalse();

		this._tracker.IsPastEnd.ShouldBeFalse();
	}

	/// <summary>
	/// 先へ進めるようにしていないとき（詳細ペインの小さいプレビュー）は、操作を受け付けず、状態も変えないことを検証します。
	/// </summary>
	[Fact]
	public void TryTurn_Disabled_IsNotAccepted() {
		this._tracker.IsEnabled = false;

		this._tracker.TryTurn(2, 1, 3).ShouldBeFalse();
		this._tracker.TryTurn(0, 1, 1).ShouldBeFalse();

		this._tracker.IsPastEnd.ShouldBeFalse();
		this._changedCount.ShouldBe(0);
	}

	/// <summary>
	/// キーを押し続けて最後のページに着いたときはそこで止まり、押し直すと先へ進むことを検証します。
	/// </summary>
	[Fact]
	public void HoldKey_StopsAtLastPageUntilPressedAgain() {
		this.PressKey(1, 3);
		for (var i = 0; i < 10; i++) {
			this.PressKey(1, 3, isRepeated: true);
		}
		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((2, false));

		this.PressKey(1, 3);

		this._tracker.IsPastEnd.ShouldBeTrue();
	}

	/// <summary>
	/// ホイールを回し続けて最後のページに着いたときはそこで止まり、間を空けて回し直すと先へ進むことを検証します。
	/// </summary>
	[Fact]
	public void SpinWheel_StopsAtLastPageUntilSpunAgain() {
		for (var i = 0; i < 20; i++) {
			this.TurnWheel(1, 4, TimeSpan.FromMilliseconds(50));
		}
		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((3, false));

		this.TurnWheel(1, 4, TimeSpan.FromMilliseconds(400));

		this._tracker.IsPastEnd.ShouldBeTrue();
	}

	/// <summary>
	/// タッチパッドのように 1 ノッチより細かい回転が続く場合も、回し直したあとは、1 ノッチ分たまったところで先へ進むことを検証します。
	/// </summary>
	[Fact]
	public void SpinWheel_SmallDeltasAfterPause_GoesPastEnd() {
		this.TurnWheel(1, 2, TimeSpan.FromMilliseconds(50));
		this._pageIndex.ShouldBe(1);

		// 間を空けたあとの最初の回転は、まだ 1 ノッチに届かない
		this._timeProvider.Now += TimeSpan.FromMilliseconds(400);
		this._tracker.NotifyWheel();
		this.TurnWheel(1, 2, TimeSpan.FromMilliseconds(16));

		this._tracker.IsPastEnd.ShouldBeTrue();
	}

	/// <summary>
	/// ホイールを回し続けている間に、いったん戻ってまた最後のページに着いたときも、そこで止まることを検証します。
	/// </summary>
	[Fact]
	public void SpinWheel_BackAndForthWithoutPause_StopsAtLastPage() {
		this._pageIndex = 2;
		this.TurnWheel(-1, 3, TimeSpan.FromSeconds(1));
		this.TurnWheel(1, 3, TimeSpan.FromMilliseconds(50));
		this.TurnWheel(1, 3, TimeSpan.FromMilliseconds(50));

		(this._pageIndex, this._tracker.IsPastEnd).ShouldBe((2, false));
	}

	/// <summary>
	/// 先にいないときに戻っても、変わったことを知らせないことを検証します。
	/// </summary>
	[Fact]
	public void Leave_RaisesEventOnlyWhenPastEnd() {
		this._tracker.Leave();
		this._changedCount.ShouldBe(0);

		this.PressKey(1, 1);
		this._tracker.Leave();
		this._tracker.Leave();

		this._changedCount.ShouldBe(2);
		this._tracker.IsPastEnd.ShouldBeFalse();
	}

	/// <summary>
	/// キーでページをめくります。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <param name="isRepeated">押しっぱなしによる繰り返しかどうか。</param>
	private void PressKey(int delta, int pageCount, bool isRepeated = false) {
		if (!isRepeated) {
			this._tracker.BeginOperation();
		}
		this.Turn(delta, pageCount);
	}

	/// <summary>
	/// 前の回転から時間を空けて、ホイールを 1 ノッチ回します。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <param name="interval">前の回転から空ける時間。</param>
	private void TurnWheel(int delta, int pageCount, TimeSpan interval) {
		this._timeProvider.Now += interval;
		this._tracker.NotifyWheel();
		this.Turn(delta, pageCount);
	}

	/// <summary>
	/// プレビューの <c>MovePage</c> と同じ順に呼び出します。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <param name="pageCount">ページ数。</param>
	private void Turn(int delta, int pageCount) {
		if (this._tracker.TryTurn(this._pageIndex, delta, pageCount)) {
			return;
		}
		var index = PagedPreviewNavigation.MovePage(this._pageIndex, delta, pageCount);
		if (index != this._pageIndex) {
			this._pageIndex = index;
			this._tracker.NotifyTurned(index, pageCount);
		}
	}
}