using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Tools;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tools;

/// <summary>
///     <see cref="BackgroundTaskStatusItemModel"/> のテストクラスです。
/// </summary>
public class BackgroundTaskStatusItemModelTests {
	/// <summary>
	///     コンストラクタで全プロパティが正しく設定されることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_SetsAllProperties() {
		// Arrange
		var completed = new ReactiveProperty<long>(5);
		var target = new ReactiveProperty<long>(10);
		var reRunCalled = false;
		var cancelCalled = false;

		// Act
		var item = new BackgroundTaskStatusItemModel(
			"テストタスク",
			completed,
			target,
			() => reRunCalled = true,
			() => cancelCalled = true);

		// Assert
		item.DisplayName.ShouldBe("テストタスク");
		item.CompletedCount.ShouldBe(completed);
		item.TargetCount.ShouldBe(target);
		item.CompletedCount.Value.ShouldBe(5);
		item.TargetCount.Value.ShouldBe(10);

		item.ReRun!();
		reRunCalled.ShouldBeTrue();

		item.Cancel!();
		cancelCalled.ShouldBeTrue();
	}

	/// <summary>
	///     Cancelがnullの場合でも正しく動作することを確認します。
	/// </summary>
	[Fact]
	public void Constructor_NullCancel_IsAllowed() {
		// Arrange & Act
		var item = new BackgroundTaskStatusItemModel(
			"タスク",
			new ReactiveProperty<long>(0),
			new ReactiveProperty<long>(0),
			() => { });

		// Assert
		item.Cancel.ShouldBeNull();
	}

	/// <summary>
	///     ReRunがnullの場合でも生成できることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_NullReRun_IsAllowed() {
		var item = new BackgroundTaskStatusItemModel(
			"タスク",
			new ReactiveProperty<long>(0),
			new ReactiveProperty<long>(0),
			null);

		item.ReRun.ShouldBeNull();
	}

	/// <summary>
	///     FromWorkerで、ワーカーの件数が使われ、キャンセルがワーカーのCancelになることを確認します。
	/// </summary>
	[Fact]
	public void FromWorker_UsesWorkerCountsAndCancel() {
		// Arrange
		using var completed = new ReactiveProperty<long>(2);
		using var target = new ReactiveProperty<long>(5);
		var worker = new Mock<IBackgroundWorker>();
		worker.Setup(x => x.CompletedCount).Returns(completed);
		worker.Setup(x => x.TargetCount).Returns(target);
		var reRunCalled = false;

		// Act
		var item = BackgroundTaskStatusItemModel.FromWorker("ワーカー", worker.Object, () => reRunCalled = true, "説明");

		// Assert
		item.DisplayName.ShouldBe("ワーカー");
		item.Description.ShouldBe("説明");
		item.CompletedCount.ShouldBeSameAs(completed);
		item.TargetCount.ShouldBeSameAs(target);

		item.Cancel!();
		worker.Verify(x => x.Cancel(), Times.Once);

		item.ReRun!();
		reRunCalled.ShouldBeTrue();
	}

	/// <summary>
	///     FromWorkerでReRunを省略した場合、ReRunがnullになることを確認します。
	/// </summary>
	[Fact]
	public void FromWorker_WithoutReRun_ReRunIsNull() {
		using var completed = new ReactiveProperty<long>(0);
		using var target = new ReactiveProperty<long>(0);
		var worker = new Mock<IBackgroundWorker>();
		worker.Setup(x => x.CompletedCount).Returns(completed);
		worker.Setup(x => x.TargetCount).Returns(target);

		var item = BackgroundTaskStatusItemModel.FromWorker("ワーカー", worker.Object);

		item.ReRun.ShouldBeNull();
		item.Cancel.ShouldNotBeNull();
	}
}