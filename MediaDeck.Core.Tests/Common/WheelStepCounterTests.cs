using MediaDeck.Common.Utilities;
using MediaDeck.Core.Tests.WebViewer;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="WheelStepCounter"/> の単体テスト。
/// </summary>
public sealed class WheelStepCounterTests {
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly WheelStepCounter _counter;

	/// <summary>
	/// 時刻を進められる時計で、テスト対象を準備します。
	/// </summary>
	public WheelStepCounterTests() {
		this._counter = new WheelStepCounter(this._timeProvider);
	}

	/// <summary>
	/// 1 ノッチごとに 1 つ進み、下へ回すと正、上へ回すと負になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(-120, 1)]
	[InlineData(120, -1)]
	[InlineData(-360, 3)]
	[InlineData(119, 0)]
	[InlineData(-119, 0)]
	[InlineData(0, 0)]
	public void Add_ReturnsStepsPerNotch(int delta, int expected) {
		this._counter.Add(delta).ShouldBe(expected);
	}

	/// <summary>
	/// 細かい回転は 1 ノッチ分たまったときに進み、余りを次に持ち越すことを検証します。
	/// </summary>
	[Fact]
	public void Add_AccumulatesSmallDeltas() {
		this._counter.Add(-50).ShouldBe(0);
		this._counter.Add(-50).ShouldBe(0);
		this._counter.Add(-50).ShouldBe(1);
		this._counter.Add(-89).ShouldBe(0);
		this._counter.Add(-1).ShouldBe(1);
	}

	/// <summary>
	/// 逆に回したとき、間が空いたとき、リセットしたときに、それまでの端数を捨てることを検証します。
	/// </summary>
	[Fact]
	public void Add_DiscardsRemainderWhenOperationChanges() {
		this._counter.Add(-100).ShouldBe(0);
		this._counter.Add(100).ShouldBe(0);
		this._counter.Add(20).ShouldBe(-1);

		this._counter.Add(-100).ShouldBe(0);
		this.Wait(300);
		this._counter.Add(-20).ShouldBe(1);

		this._counter.Add(-100).ShouldBe(0);
		this.Wait(301);
		this._counter.Add(-20).ShouldBe(0);

		this._counter.Add(-99).ShouldBe(0);
		this._counter.Reset();
		this._counter.Add(-119).ShouldBe(0);
	}

	/// <summary>
	/// スクロールに使った後は、回転が続いている間は進まず、途切れてから回すと進むことを検証します。
	/// </summary>
	[Fact]
	public void IgnoreUntilPause_SuppressesStepsUntilWheelStops() {
		this._counter.Add(-100).ShouldBe(0);
		this._counter.IgnoreUntilPause();
		this._counter.Add(-120).ShouldBe(0);
		// 回し続けている間は、合計で 300 ミリ秒を超えても途切れたとみなさない
		this.Wait(200);
		this._counter.Add(-120).ShouldBe(0);
		this.Wait(200);
		this._counter.Add(-120).ShouldBe(0);

		this.Wait(301);
		this._counter.Add(-119).ShouldBe(0);
		this._counter.Add(-1).ShouldBe(1);
	}

	/// <summary>
	/// 時間を進めます。
	/// </summary>
	/// <param name="milliseconds">進める時間（ミリ秒）。</param>
	private void Wait(int milliseconds) {
		this._timeProvider.Now += TimeSpan.FromMilliseconds(milliseconds);
	}
}