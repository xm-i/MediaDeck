using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="SlideshowViewModel"/> のテスト。
/// </summary>
public class SlideshowViewModelTests {
	private static AppStateModel CreateAppState() {
		return new AppStateModel(new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel()));
	}

	/// <summary>
	/// 順番どおりのときは次へ進み、最後の次は先頭に戻ることを検証します。
	/// </summary>
	[Theory]
	[InlineData(-1, 3, 0)]
	[InlineData(0, 3, 1)]
	[InlineData(2, 3, 0)]
	[InlineData(0, 1, 0)]
	[InlineData(0, 0, -1)]
	public void GetNextIndex_Sequential_WrapsAround(int current, int count, int expected) {
		SlideshowViewModel.GetNextIndex(current, count, isRandom: false, new Random(1)).ShouldBe(expected);
	}

	/// <summary>
	/// ランダムのときは範囲内で、今と同じファイルは選ばないことを検証します。
	/// </summary>
	[Fact]
	public void GetNextIndex_Random_NeverRepeatsCurrent() {
		var random = new Random(42);
		var seen = new HashSet<int>();
		for (var i = 0; i < 200; i++) {
			var next = SlideshowViewModel.GetNextIndex(2, 5, isRandom: true, random);
			next.ShouldBeInRange(0, 4);
			next.ShouldNotBe(2);
			seen.Add(next);
		}
		seen.ShouldBe([0, 1, 3, 4], ignoreOrder: true);
	}

	/// <summary>
	/// 表示間隔が範囲内の整数秒に丸められることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 1)]
	[InlineData(2.4, 2)]
	[InlineData(2.6, 3)]
	[InlineData(10000, 600)]
	[InlineData(double.NaN, 1)]
	public void NormalizeInterval_ClampsAndRounds(double seconds, int expected) {
		SlideshowViewModel.NormalizeInterval(seconds).ShouldBe(expected);
	}

	/// <summary>
	/// 保存済みの設定で始まり、画面で変えた設定がアプリ状態に保存されることを検証します。
	/// </summary>
	[Fact]
	public void Settings_AreLoadedFromAndSavedToAppState() {
		var appState = CreateAppState();
		appState.SlideshowIntervalSeconds.Value = 8;
		appState.SlideshowIsRandom.Value = true;
		using var sut = new SlideshowViewModel(appState);

		sut.IntervalSeconds.Value.ShouldBe(8);
		sut.IsRandom.Value.ShouldBeTrue();

		sut.IntervalSeconds.Value = 3.2;
		sut.IsRandom.Value = false;

		appState.SlideshowIntervalSeconds.Value.ShouldBe(3);
		appState.SlideshowIsRandom.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 開始・一時停止・終了で状態が切り替わることを検証します。
	/// </summary>
	[Fact]
	public void StartTogglePauseStop_UpdateState() {
		using var sut = new SlideshowViewModel(CreateAppState());

		sut.TogglePause();
		sut.IsPaused.Value.ShouldBeFalse();

		sut.Start();
		sut.IsRunning.Value.ShouldBeTrue();
		sut.TogglePause();
		sut.IsPaused.Value.ShouldBeTrue();

		sut.Stop();
		sut.IsRunning.Value.ShouldBeFalse();
		sut.IsPaused.Value.ShouldBeFalse();
	}
}