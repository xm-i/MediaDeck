using MediaDeck.WebViewer.Media;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="HlsRequestedPositions"/> の単体テスト。
/// </summary>
public sealed class HlsRequestedPositionsTests {
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly HlsRequestedPositions _positions;

	/// <summary>
	/// 時刻をテストから進められる再生位置を準備します。
	/// </summary>
	public HlsRequestedPositionsTests() {
		this._positions = new HlsRequestedPositions(this._timeProvider);
	}

	/// <summary>
	/// 続けて再生している間は、前後して届いた要求も含めて 1 つの再生位置として進めることを検証します。
	/// </summary>
	[Fact]
	public void Mark_ConsecutiveSegments_MovesSinglePosition() {
		foreach (var segment in new[] { 0, 1, 3, 2, 4, 7 }) {
			this._positions.Mark(segment);
		}

		this._positions.Earliest.ShouldBe(7);
		this._positions.Latest.ShouldBe(7);
	}

	/// <summary>
	/// 離れた位置の再生は、交互に要求されても別々の再生位置として保持することを検証します。
	/// </summary>
	[Fact]
	public void Mark_DistantSegments_KeepsBothPositions() {
		for (var i = 0; i < 5; i++) {
			this._positions.Mark(10 + i);
			this._positions.Mark(50 + i);
		}

		this._positions.Earliest.ShouldBe(14);
		this._positions.Latest.ShouldBe(54);
	}

	/// <summary>
	/// 要求のなくなった再生位置だけを取り除き、すべてなくなった場合は位置なしになることを検証します。
	/// </summary>
	[Fact]
	public void RemoveExpired_RemovesOnlyOldPositions() {
		this._positions.Earliest.ShouldBeNull();
		this._positions.Latest.ShouldBeNull();
		this._positions.Mark(10);
		this._timeProvider.Now += TimeSpan.FromSeconds(40);
		this._positions.Mark(50);
		this._timeProvider.Now += TimeSpan.FromSeconds(20);

		this._positions.RemoveExpired(TimeSpan.FromMinutes(1));
		this._positions.Earliest.ShouldBe(10);

		this._timeProvider.Now += TimeSpan.FromSeconds(1);
		this._positions.GetIdleTime().ShouldBe(TimeSpan.FromSeconds(21));
		this._positions.RemoveExpired(TimeSpan.FromMinutes(1));
		this._positions.Earliest.ShouldBe(50);

		this._timeProvider.Now += TimeSpan.FromMinutes(1);
		this._positions.RemoveExpired(TimeSpan.FromMinutes(1));
		this._positions.Earliest.ShouldBeNull();
		this._positions.Latest.ShouldBeNull();
	}
}