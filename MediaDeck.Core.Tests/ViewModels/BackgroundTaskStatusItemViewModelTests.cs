using MediaDeck.Core.Models.Tools;
using MediaDeck.ViewModels.Panes.StatusPanes;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="BackgroundTaskStatusItemViewModel"/> の再実行可否に関する単体テストです。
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
}