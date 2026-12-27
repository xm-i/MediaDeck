using MediaDeck.Core.Models.Tools;
using MediaDeck.ViewModels.Panes.StatusPanes;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="BackgroundTaskStatusItemViewModel"/> の単体テストです。
/// </summary>
public class BackgroundTaskStatusItemViewModelTests {
	/// <summary>
	/// 再実行処理が無いタスクは、停止中でも再実行できないことを確認します。
	/// </summary>
	[Fact]
	public void CanReRun_WhenReRunIsNull_IsFalse() {
		using var completed = new ReactiveProperty<long>(0);
		using var target = new ReactiveProperty<long>(0);
		using var model = new BackgroundTaskStatusItemModel("タスク", completed, target, null, () => { });
		using var vm = new BackgroundTaskStatusItemViewModel(model, new StubStringProvider());

		vm.IsRunning.Value.ShouldBeFalse();
		vm.CanReRun.Value.ShouldBeFalse();
		vm.ReRunCommand.CanExecute().ShouldBeFalse();
	}

	/// <summary>
	/// 再実行処理があるタスクは、停止中なら再実行でき、実行すると再実行処理が呼ばれることを確認します。
	/// </summary>
	[Fact]
	public void CanReRun_WhenReRunExistsAndIdle_IsTrueAndExecutesReRun() {
		using var completed = new ReactiveProperty<long>(0);
		using var target = new ReactiveProperty<long>(0);
		var reRunCalled = false;
		using var model = new BackgroundTaskStatusItemModel("タスク", completed, target, () => reRunCalled = true);
		using var vm = new BackgroundTaskStatusItemViewModel(model, new StubStringProvider());

		vm.CanReRun.Value.ShouldBeTrue();
		vm.ReRunCommand.CanExecute().ShouldBeTrue();

		vm.ReRunCommand.Execute(Unit.Default);

		reRunCalled.ShouldBeTrue();
	}

	/// <summary>
	/// 詳しい画面を開けるかどうかがモデルに従って変わり、詳しい画面が無いタスクでは常に false になることを確認します。
	/// </summary>
	[Fact]
	public async Task CanOpenDetail_ReflectsModel() {
		using var completed = new ReactiveProperty<long>(0);
		using var target = new ReactiveProperty<long>(0);
		using var canOpenDetail = new ReactiveProperty<bool>(false);
		using var model = new BackgroundTaskStatusItemModel("タスク", completed, target, null, canOpenDetail: canOpenDetail);
		using var vm = new BackgroundTaskStatusItemViewModel(model, new StubStringProvider());
		using var modelWithoutDetail = new BackgroundTaskStatusItemModel("タスク", completed, target, null);
		using var vmWithoutDetail = new BackgroundTaskStatusItemViewModel(modelWithoutDetail, new StubStringProvider());

		vm.CanOpenDetail.Value.ShouldBeFalse();
		vmWithoutDetail.CanOpenDetail.Value.ShouldBeFalse();

		// 値は同期コンテキストを経由して反映されるため、反映されるまで待つ
		var opened = vm.CanOpenDetail.FirstAsync(x => x);
		canOpenDetail.Value = true;
		await opened.WaitAsync(TestTimeouts.Wait);

		vmWithoutDetail.CanOpenDetail.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 件数に応じて、待機中・実行中・完了のどれか 1 つだけになることを確認します。
	/// </summary>
	[Theory]
	[InlineData(0, 0, "BackgroundTask_StatusIdle")]
	[InlineData(3, 10, "BackgroundTask_StatusRunning")]
	[InlineData(10, 10, "BackgroundTask_StatusCompleted")]
	public void StatusText_ReflectsCounts(long completedCount, long targetCount, string expected) {
		// 完了件数と対象件数は別々に届く。アプリと同じく 1 つのスレッドで順に反映する
		using var context = new ManualSynchronizationContext();
		using var completed = new ReactiveProperty<long>(completedCount);
		using var target = new ReactiveProperty<long>(targetCount);
		using var model = new BackgroundTaskStatusItemModel("タスク", completed, target, null);
		using var vm = new BackgroundTaskStatusItemViewModel(model, new StubStringProvider());

		// 件数は間引いて反映されるため、両方とも反映されるまで待つ
		SpinWait.SpinUntil(() => {
			context.RunAll();
			return vm.CompletedCount.Value == completedCount && vm.TargetCount.Value == targetCount;
		}, TestTimeouts.Wait).ShouldBeTrue();

		vm.StatusText.Value.ShouldBe(expected);
		new[] { vm.IsIdle.Value, vm.IsRunning.Value, vm.IsCompleted.Value }.Count(x => x).ShouldBe(1);
	}

	/// <summary>
	/// 件数の表示が、対象なし・実行中・完了で切り替わることを確認します。
	/// </summary>
	[Fact]
	public void FormatProgress_ReflectsCounts() {
		BackgroundTaskStatusItemViewModel.FormatProgress(0, 0).ShouldBe(string.Empty);
		BackgroundTaskStatusItemViewModel.FormatProgress(1234, 5678).ShouldBe($"{1234:N0} / {5678:N0}");
		BackgroundTaskStatusItemViewModel.FormatProgress(5678, 5678).ShouldBe($"{5678:N0}");
	}

	/// <summary>
	/// 進捗率は切り捨てで、終わる前に 100% にならず、範囲外の件数でも 0〜100% に収まることを確認します。
	/// </summary>
	[Theory]
	[InlineData(0, 0, 0)]
	[InlineData(999, 1000, 99)]
	[InlineData(1000, 1000, 100)]
	[InlineData(10, 3, 100)]
	public void FormatPercent_FloorsAndClamps(long completed, long target, int expected) {
		BackgroundTaskStatusItemViewModel.FormatPercent(completed, target).ShouldBe($"{expected / 100d:P0}");
	}
}