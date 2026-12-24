using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="DetailPreviewStagingCoordinator"/> の段階的プレビュー昇格ステートマシンを検証する単体テスト。
/// </summary>
public sealed class DetailPreviewStagingCoordinatorTests {
	private static IMediaItemViewModel CreateItem() {
		return new Mock<IMediaItemViewModel>().Object;
	}

	/// <summary>
	/// 初回選択時はデバウンスせず即座に本プレビューへ昇格することを検証します。
	/// </summary>
	[Fact]
	public void Select_InitialItem_PromotesImmediately() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();

		var action = coordinator.Select(itemA);

		action.CancelTimer.ShouldBeTrue();
		action.StartTimer.ShouldBeFalse();
		action.UpdateThumbnail.ShouldBeTrue();
		action.ThumbnailItem.ShouldBeSameAs(itemA);
		action.ClearPromotedPreview.ShouldBeFalse();
		action.PromoteItem.ShouldBeSameAs(itemA);
		coordinator.CurrentItem.ShouldBeSameAs(itemA);
		coordinator.PromotedItem.ShouldBeSameAs(itemA);
		coordinator.IsStaging.ShouldBeFalse();
	}

	/// <summary>
	/// 通常移動時は 300px サムネイルを即表示して前プレビューを消し、タイマー満了で本プレビューへ昇格することを検証します。
	/// </summary>
	[Fact]
	public void Select_SubsequentItem_StagesThumbnailThenPromotesOnTimerElapsed() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();
		var itemB = CreateItem();
		coordinator.Select(itemA);

		var selectAction = coordinator.Select(itemB);
		selectAction.CancelTimer.ShouldBeTrue();
		selectAction.StartTimer.ShouldBeTrue();
		selectAction.UpdateThumbnail.ShouldBeTrue();
		selectAction.ThumbnailItem.ShouldBeSameAs(itemB);
		selectAction.ClearPromotedPreview.ShouldBeTrue();
		selectAction.PromoteItem.ShouldBeNull();
		coordinator.IsStaging.ShouldBeTrue();

		var promoteAction = coordinator.OnTimerElapsed();
		promoteAction.PromoteItem.ShouldBeSameAs(itemB);
		promoteAction.StartTimer.ShouldBeFalse();
		coordinator.IsStaging.ShouldBeFalse();
		coordinator.PromotedItem.ShouldBeSameAs(itemB);

		// 昇格済みの状態で再度タイマー満了しても何もしない
		coordinator.OnTimerElapsed().ShouldBe(DetailPreviewAction.None);
	}

	/// <summary>
	/// 連続移動時は途中アイテムを昇格せず、最後に止まったアイテムだけが昇格されることを検証します。
	/// </summary>
	[Fact]
	public void Select_RapidSequence_OnlyLatestItemIsPromoted() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();
		var itemB = CreateItem();
		var itemC = CreateItem();
		coordinator.Select(itemA);

		coordinator.Select(itemB);
		var actionC = coordinator.Select(itemC);

		actionC.CancelTimer.ShouldBeTrue();
		actionC.StartTimer.ShouldBeTrue();
		actionC.ThumbnailItem.ShouldBeSameAs(itemC);
		coordinator.CurrentItem.ShouldBeSameAs(itemC);
		coordinator.PromotedItem.ShouldBeNull();

		var promoteAction = coordinator.OnTimerElapsed();
		promoteAction.PromoteItem.ShouldBeSameAs(itemC);
		coordinator.PromotedItem.ShouldBeSameAs(itemC);
	}

	/// <summary>
	/// <c>forceImmediate: true</c> の場合は移動先を待機なしで即座に昇格することを検証します。
	/// </summary>
	[Fact]
	public void Select_WithForceImmediate_PromotesWithoutTimer() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();
		var itemB = CreateItem();
		coordinator.Select(itemA);

		var action = coordinator.Select(itemB, forceImmediate: true);

		action.CancelTimer.ShouldBeTrue();
		action.StartTimer.ShouldBeFalse();
		action.UpdateThumbnail.ShouldBeTrue();
		action.ThumbnailItem.ShouldBeSameAs(itemB);
		action.PromoteItem.ShouldBeSameAs(itemB);
		coordinator.IsStaging.ShouldBeFalse();
	}

	/// <summary>
	/// ステージング中に <see cref="DetailPreviewStagingCoordinator.PromoteImmediately"/> を呼ぶとタイマーをキャンセルして即昇格することを検証します。
	/// </summary>
	[Fact]
	public void PromoteImmediately_WhileStaging_CancelsTimerAndPromotes() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();
		var itemB = CreateItem();
		coordinator.Select(itemA);
		coordinator.Select(itemB);

		var action = coordinator.PromoteImmediately();

		action.CancelTimer.ShouldBeTrue();
		action.StartTimer.ShouldBeFalse();
		action.PromoteItem.ShouldBeSameAs(itemB);
		coordinator.IsStaging.ShouldBeFalse();
		coordinator.OnTimerElapsed().ShouldBe(DetailPreviewAction.None);
	}

	/// <summary>
	/// ステージング中に null 選択またはリセットを行うとすべてクリアされ、後続のタイマー満了が無視されることを検証します。
	/// </summary>
	[Fact]
	public void SelectNull_WhileStaging_ClearsAllAndIgnoresTimerElapsed() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();
		var itemB = CreateItem();
		coordinator.Select(itemA);
		coordinator.Select(itemB);

		var clearAction = coordinator.Select(null);

		clearAction.CancelTimer.ShouldBeTrue();
		clearAction.StartTimer.ShouldBeFalse();
		clearAction.UpdateThumbnail.ShouldBeTrue();
		clearAction.ThumbnailItem.ShouldBeNull();
		clearAction.ClearPromotedPreview.ShouldBeTrue();
		clearAction.PromoteItem.ShouldBeNull();
		coordinator.CurrentItem.ShouldBeNull();
		coordinator.PromotedItem.ShouldBeNull();
		coordinator.IsStaging.ShouldBeFalse();
		coordinator.OnTimerElapsed().ShouldBe(DetailPreviewAction.None);
	}

	/// <summary>
	/// 同一アイテムを再選択したときの冪等性と、ステージング中の即時昇格要求を検証します。
	/// </summary>
	[Fact]
	public void Select_SameItem_IsIdempotentOrPromotesIfForced() {
		var coordinator = new DetailPreviewStagingCoordinator();
		var itemA = CreateItem();
		var itemB = CreateItem();

		coordinator.Select(itemA);
		coordinator.Select(itemA).ShouldBe(DetailPreviewAction.None);

		coordinator.Select(itemB);
		coordinator.Select(itemB).ShouldBe(DetailPreviewAction.None);
		coordinator.IsStaging.ShouldBeTrue();

		var forced = coordinator.Select(itemB, forceImmediate: true);
		forced.CancelTimer.ShouldBeTrue();
		forced.PromoteItem.ShouldBeSameAs(itemB);
		coordinator.IsStaging.ShouldBeFalse();
	}
}