using System.Collections.Concurrent;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Services.Logging;
using MediaDeck.Core.Stores.State;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.ViewModels.Panes.GroupPanes;
using MediaDeck.ViewModels.Panes.LeftPanes;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Panes.SortPanes;
using MediaDeck.ViewModels.Panes.StatusPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Tabs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// 起動時およびウィンドウ・タブ操作時における非アクティブタブ遅延ロードの動作を検証する単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class TabLazyLoadTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="TabLazyLoadTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TabLazyLoadTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// 複数タブが保存されている状態で起動した際、アクティブタブのみがロードされ、非アクティブタブは未ロードのまま維持されることを検証します。
	/// </summary>
	[Fact]
	public void Startup_LoadsOnlyActiveTab_AndKeepsInactiveTabsUnloaded() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var windowState = env.CreateWindowState([tabState1, tabState2, tabState3], tabState2.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);

		vm.SelectedTab.Value.ShouldNotBeNull();
		vm.SelectedTab.Value.TabState.TabId.ShouldBe(tabState2.TabId);

		var tab1 = vm.Tabs.First(t => t.TabState.TabId == tabState1.TabId);
		var tab2 = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);
		var tab3 = vm.Tabs.First(t => t.TabState.TabId == tabState3.TabId);

		tab2.IsLoaded.ShouldBeTrue();
		tab2.Content.Value.ShouldNotBeNull();
		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(1);

		tab1.IsLoaded.ShouldBeFalse();
		tab1.Content.Value.ShouldBeNull();
		env.GetTracker(tabState1.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState1.TabId).ReloadCallCount.ShouldBe(0);

		tab3.IsLoaded.ShouldBeFalse();
		tab3.Content.Value.ShouldBeNull();
		env.GetTracker(tabState3.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState3.TabId).ReloadCallCount.ShouldBe(0);
	}

	/// <summary>
	/// 番号でタブを選べること、9 は最後のタブになること、番号のタブがないときは選択が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SelectTabByNumber_SelectsTabFromLeft() {
		using var env = new TestEnvironment();
		var tabStates = new[] { env.CreateTabState("Tab 1"), env.CreateTabState("Tab 2"), env.CreateTabState("Tab 3") };
		using var vm = env.CreateMainWindowViewModel(env.CreateWindowState([.. tabStates], tabStates[0].TabId));

		vm.SelectTabByNumber(2);
		vm.SelectedTab.Value?.TabState.TabId.ShouldBe(tabStates[1].TabId);

		vm.SelectTabByNumber(4);
		vm.SelectedTab.Value?.TabState.TabId.ShouldBe(tabStates[1].TabId);

		vm.SelectTabByNumber(9);
		vm.SelectedTab.Value?.TabState.TabId.ShouldBe(tabStates[2].TabId);
	}

	/// <summary>
	/// 非アクティブタブを初めて選択したタイミングで、そのタブのみコンテンツ生成と初回ロードが実行されることを検証します。
	/// </summary>
	[Fact]
	public void SelectingInactiveTab_LoadsOnlySelectedTabOnFirstActivation() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var windowState = env.CreateWindowState([tabState1, tabState2, tabState3], tabState2.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var tab1 = vm.Tabs.First(t => t.TabState.TabId == tabState1.TabId);
		var tab2 = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);
		var tab3 = vm.Tabs.First(t => t.TabState.TabId == tabState3.TabId);

		vm.SelectedTab.Value = tab1;

		tab1.IsLoaded.ShouldBeTrue();
		tab1.Content.Value.ShouldNotBeNull();
		env.GetTracker(tabState1.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState1.TabId).ReloadCallCount.ShouldBe(1);

		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(1);

		tab3.IsLoaded.ShouldBeFalse();
		tab3.Content.Value.ShouldBeNull();
		env.GetTracker(tabState3.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState3.TabId).ReloadCallCount.ShouldBe(0);
	}

	/// <summary>
	/// 既にロード済みのタブを再選択しても、コンテンツの再生成および再ロードが重複実行されないことを検証します。
	/// </summary>
	[Fact]
	public void ReselectingAlreadyLoadedTab_IsIdempotent() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var windowState = env.CreateWindowState([tabState1, tabState2], tabState2.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var tab1 = vm.Tabs.First(t => t.TabState.TabId == tabState1.TabId);
		var tab2 = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);

		vm.SelectedTab.Value = tab1;
		vm.SelectedTab.Value = tab2;
		tab2.EnsureLoaded();

		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(1);
		env.GetTracker(tabState1.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState1.TabId).ReloadCallCount.ShouldBe(1);
	}

	/// <summary>
	/// SelectedTabId が未設定または存在しないGUIDの場合、先頭タブへフォールバックして先頭タブのみロードされることを検証します。
	/// </summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Startup_FallsBackToFirstTab_WhenSelectedTabIdIsNullOrInvalid(bool useNullSelectedTabId) {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var initialSelectedId = useNullSelectedTabId ? (Guid?)null : Guid.NewGuid();
		var windowState = env.CreateWindowState([tabState1, tabState2, tabState3], initialSelectedId);

		using var vm = env.CreateMainWindowViewModel(windowState);

		vm.SelectedTab.Value.ShouldNotBeNull();
		vm.SelectedTab.Value.TabState.TabId.ShouldBe(tabState1.TabId);
		windowState.SelectedTabId.Value.ShouldBe(tabState1.TabId);

		env.GetTracker(tabState1.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState1.TabId).ReloadCallCount.ShouldBe(1);
		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(0);
		env.GetTracker(tabState3.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState3.TabId).ReloadCallCount.ShouldBe(0);
	}

	/// <summary>
	/// 新規タブを追加した際、そのタブが選択されて即座にロードされることを検証します。
	/// </summary>
	[Fact]
	public void AddTab_SelectsAndLoadsNewTabImmediately() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var windowState = env.CreateWindowState([tabState1], tabState1.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		vm.AddTab();

		var addedTab = vm.SelectedTab.Value;
		addedTab.ShouldNotBeNull();
		addedTab.TabState.TabId.ShouldNotBe(tabState1.TabId);
		addedTab.IsLoaded.ShouldBeTrue();
		addedTab.Content.Value.ShouldNotBeNull();

		var tracker = env.GetTracker(addedTab.TabState.TabId);
		tracker.FactoryCallCount.ShouldBe(1);
		tracker.ReloadCallCount.ShouldBe(1);
	}

	/// <summary>
	/// 唯一のウィンドウで最後のタブを閉じた際、空のウィンドウにならないよう新しいタブが開かれて選択されることを検証します。
	/// </summary>
	[Fact]
	public void CloseTab_LastTabOfOnlyWindow_OpensNewTab() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var windowState = env.CreateWindowState([tabState1], tabState1.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		vm.CloseTab(vm.Tabs.Single());

		env.StateStore.RootState.Windows.ShouldContain(windowState);
		var newTab = vm.Tabs.ShouldHaveSingleItem();
		newTab.TabState.TabId.ShouldNotBe(tabState1.TabId);
		vm.SelectedTab.Value.ShouldBe(newTab);
		env.StateStore.RootState.Tabs.ShouldNotContain(tabState1);
	}

	/// <summary>
	/// 他にウィンドウがある状態で最後のタブを閉じた際、タブを追加せずにウィンドウが閉じられることを検証します。
	/// </summary>
	[Fact]
	public void CloseTab_LastTabWithOtherWindow_ClosesWindow() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var windowState1 = env.CreateWindowState([tabState1], tabState1.TabId);
		env.CreateWindowState([tabState2], tabState2.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState1);
		vm.CloseTab(vm.Tabs.Single());

		env.StateStore.RootState.Windows.ShouldNotContain(windowState1);
		vm.Tabs.ShouldBeEmpty();
	}

	/// <summary>
	/// 未ロードの非アクティブタブを閉じた際、ロードが一度も発生せず例外なく破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CloseTab_UnloadedInactiveTab_DisposesWithoutLoading() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var windowState = env.CreateWindowState([tabState1, tabState2, tabState3], tabState1.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var tab2 = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);
		var tab3 = vm.Tabs.First(t => t.TabState.TabId == tabState3.TabId);

		Should.NotThrow(() => vm.CloseTab(tab2));

		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(0);
		tab2.DisposeState.ShouldBe(DisposeState.Disposed);
		Should.Throw<ObjectDisposedException>(() => tabState2.ServiceProvider.GetRequiredService<TabStateModel>());

		tab3.IsLoaded.ShouldBeFalse();
		env.GetTracker(tabState3.TabId).FactoryCallCount.ShouldBe(0);
		vm.SelectedTab.Value?.TabState.TabId.ShouldBe(tabState1.TabId);
	}

	/// <summary>
	/// 選択中のタブを閉じた際、次に選択される未ロードタブが自動的にロードされることを検証します。
	/// </summary>
	[Fact]
	public void CloseTab_SelectedTab_AutomaticallyLoadsNextSelectedTab() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var windowState = env.CreateWindowState([tabState1, tabState2, tabState3], tabState2.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var tab1 = vm.Tabs.First(t => t.TabState.TabId == tabState1.TabId);
		var tab2 = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);
		var tab3 = vm.Tabs.First(t => t.TabState.TabId == tabState3.TabId);

		vm.CloseTab(tab2);

		vm.SelectedTab.Value.ShouldBeSameAs(tab3);
		tab3.IsLoaded.ShouldBeTrue();
		env.GetTracker(tabState3.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState3.TabId).ReloadCallCount.ShouldBe(1);

		tab1.IsLoaded.ShouldBeFalse();
		env.GetTracker(tabState1.TabId).FactoryCallCount.ShouldBe(0);
	}

	/// <summary>
	/// 通知の検索し直すボタンを押すと、そのウィンドウの読み込み済みのタブだけで検索し直し、未ロードのタブと別のウィンドウのタブには影響しないことを検証します（#589）。
	/// </summary>
	[Fact]
	public void SearchAgainFromNotification_ReloadsOnlyLoadedTabsInWindow() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var otherWindowTab = env.CreateTabState("Tab 4");
		using var vm = env.CreateMainWindowViewModel(env.CreateWindowState([tabState1, tabState2, tabState3], tabState1.TabId));
		using var otherVm = env.CreateMainWindowViewModel(env.CreateWindowState([otherWindowTab], otherWindowTab.TabId));
		vm.SelectedTab.Value = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);

		vm.GlobalInfoBarViewModel.SearchAgainCommand.Execute(Unit.Default);

		env.GetTracker(tabState1.TabId).ReloadCallCount.ShouldBe(2);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(2);
		env.GetTracker(tabState3.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(otherWindowTab.TabId).ReloadCallCount.ShouldBe(1);
	}

	/// <summary>
	/// 未ロードタブを別ウィンドウへ移動しても移動時点ではロードされず、移動先ウィンドウで選択された際に初めてロードされることを検証します。
	/// </summary>
	[Fact]
	public void MoveUnloadedTabToAnotherWindow_DelaysLoadUntilSelectedInTargetWindow() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var windowState1 = env.CreateWindowState([tabState1, tabState2], tabState1.TabId);
		var windowState2 = env.CreateWindowState([tabState3], tabState3.TabId);

		using var vm1 = env.CreateMainWindowViewModel(windowState1);
		using var vm2 = env.CreateMainWindowViewModel(windowState2);

		var tab2InWindow1 = vm1.Tabs.First(t => t.TabState.TabId == tabState2.TabId);
		vm1.DetachTab(tab2InWindow1);
		windowState2.TabIds.Add(tabState2.TabId);

		var tab2InWindow2 = vm2.Tabs.First(t => t.TabState.TabId == tabState2.TabId);
		tab2InWindow2.ShouldBeSameAs(tab2InWindow1);
		tab2InWindow2.DisposeState.ShouldBe(DisposeState.NotDisposed);
		tab2InWindow2.IsLoaded.ShouldBeFalse();
		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(0);

		vm2.SelectedTab.Value = tab2InWindow2;

		tab2InWindow2.IsLoaded.ShouldBeTrue();
		env.GetTracker(tabState2.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState2.TabId).ReloadCallCount.ShouldBe(1);
	}

	/// <summary>
	/// タブを別ウィンドウへ移すと、指定した位置に挿入されて選択・ロードされ、元のウィンドウでは残ったタブが選択されることを検証します。
	/// 範囲外の位置を指定した場合は、先頭または末尾に入ります。
	/// </summary>
	/// <param name="insertIndex">指定する挿入位置。</param>
	/// <param name="expectedIndex">実際に挿入される位置。</param>
	[Theory]
	[InlineData(0, 0)]
	[InlineData(1, 1)]
	[InlineData(2, 2)]
	[InlineData(-1, 0)]
	[InlineData(99, 2)]
	public void MoveTabToWindow_InsertsAtIndexAndSelectsInTargetWindow(int insertIndex, int expectedIndex) {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var tabState4 = env.CreateTabState("Tab 4");
		var windowState1 = env.CreateWindowState([tabState1, tabState2], tabState1.TabId);
		var windowState2 = env.CreateWindowState([tabState3, tabState4], tabState3.TabId);
		using var vm1 = env.CreateMainWindowViewModel(windowState1);
		using var vm2 = env.CreateMainWindowViewModel(windowState2);
		var movedTab = vm1.Tabs.First(t => t.TabState.TabId == tabState1.TabId);

		vm1.MoveTabToWindow(tabState1.TabId, windowState2.WindowId, insertIndex).ShouldBeTrue();

		windowState1.TabIds.ShouldBe([tabState2.TabId]);
		vm1.SelectedTab.Value?.TabState.TabId.ShouldBe(tabState2.TabId);
		windowState2.TabIds.Count.ShouldBe(3);
		windowState2.TabIds.IndexOf(tabState1.TabId).ShouldBe(expectedIndex);
		vm2.Tabs.Select(t => t.TabState.TabId).ShouldBe(windowState2.TabIds);
		windowState2.SelectedTabId.Value.ShouldBe(tabState1.TabId);
		vm2.SelectedTab.Value.ShouldBeSameAs(movedTab);
		movedTab.DisposeState.ShouldBe(DisposeState.NotDisposed);
		env.StateStore.RootState.Tabs.ShouldContain(tabState1);
		// 移しただけでは、読み込み済みの内容を作り直さない
		env.GetTracker(tabState1.TabId).FactoryCallCount.ShouldBe(1);
		env.GetTracker(tabState1.TabId).ReloadCallCount.ShouldBe(1);
	}

	/// <summary>
	/// 最後のタブを別ウィンドウへ移すと、タブを残したまま元のウィンドウだけが閉じられることを検証します。
	/// </summary>
	[Fact]
	public void MoveTabToWindow_ClosesSourceWindowWhenLastTabIsMoved() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var windowState1 = env.CreateWindowState([tabState1], tabState1.TabId);
		var windowState2 = env.CreateWindowState([tabState2], tabState2.TabId);
		using var vm1 = env.CreateMainWindowViewModel(windowState1);
		using var vm2 = env.CreateMainWindowViewModel(windowState2);

		vm1.MoveTabToWindow(tabState1.TabId, windowState2.WindowId, 1).ShouldBeTrue();

		env.StateStore.RootState.Windows.ShouldBe([windowState2]);
		env.StateStore.RootState.Tabs.ShouldContain(tabState1);
		windowState2.TabIds.ShouldBe([tabState2.TabId, tabState1.TabId]);
	}

	/// <summary>
	/// すべてのタブを、並びを保ったまま別のウィンドウの末尾へ移せることを検証します。
	/// </summary>
	[Fact]
	public void MoveAllTabsToWindow_AppendsAllTabsToTargetWindow() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var tabState3 = env.CreateTabState("Tab 3");
		var windowState1 = env.CreateWindowState([tabState1, tabState2], tabState1.TabId);
		var windowState2 = env.CreateWindowState([tabState3], tabState3.TabId);
		var vm1 = env.CreateMainWindowViewModel(windowState1);

		vm1.MoveAllTabsToWindow(windowState2.WindowId).ShouldBeTrue();

		windowState1.TabIds.ShouldBeEmpty();
		windowState2.TabIds.ShouldBe([tabState3.TabId, tabState1.TabId, tabState2.TabId]);
		// 元のウィンドウを閉じても、移したタブは残る
		vm1.Dispose();
		env.StateStore.RootState.Tabs.ShouldBe([tabState1, tabState2, tabState3]);
	}

	/// <summary>
	/// 移動先のウィンドウが見つからない場合は、失敗を返し、タブが元のウィンドウに残ることを検証します。
	/// </summary>
	[Fact]
	public void MoveAllTabsToWindow_KeepsTabsWhenTargetIsMissing() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var windowState1 = env.CreateWindowState([tabState1, tabState2], tabState1.TabId);
		using var vm1 = env.CreateMainWindowViewModel(windowState1);

		vm1.MoveAllTabsToWindow(Guid.NewGuid()).ShouldBeFalse();

		windowState1.TabIds.ShouldBe([tabState1.TabId, tabState2.TabId]);
		env.StateStore.RootState.Tabs.ShouldBe([tabState1, tabState2]);
	}

	/// <summary>
	/// 移動先が同じウィンドウの場合や、移動先またはタブが見つからない場合は、何も変えないことを検証します。
	/// </summary>
	[Fact]
	public void MoveTabToWindow_DoesNothingWhenTargetOrTabIsInvalid() {
		using var env = new TestEnvironment();
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var windowState1 = env.CreateWindowState([tabState1], tabState1.TabId);
		var windowState2 = env.CreateWindowState([tabState2], tabState2.TabId);
		using var vm1 = env.CreateMainWindowViewModel(windowState1);

		vm1.MoveTabToWindow(tabState1.TabId, windowState1.WindowId, 0).ShouldBeFalse();
		vm1.MoveTabToWindow(tabState1.TabId, Guid.NewGuid(), 0).ShouldBeFalse();
		vm1.MoveTabToWindow(tabState2.TabId, windowState2.WindowId, 0).ShouldBeFalse();

		env.StateStore.RootState.Windows.ShouldBe([windowState1, windowState2]);
		windowState1.TabIds.ShouldBe([tabState1.TabId]);
		windowState2.TabIds.ShouldBe([tabState2.TabId]);
	}

	/// <summary>
	/// ロード済みタブのすべての状態（表示名を除く、検索・ビューアーの状態を含む）の変更が、
	/// <see cref="AppStateModel.DefaultTabState"/> へ同期されることを検証します。
	/// 状態を追加したのに TabViewModel.SubscribeDefaultTabStateSync の更新を忘れると失敗します。
	/// </summary>
	[Fact]
	public void DefaultTabStateSync_SyncsEveryReactivePropertyAfterLoad() {
		using var env = new TestEnvironment();
		var defaultTabState = env.StateStore.RootState.AppState.DefaultTabState;
		var tabState = env.CreateTabState("Sync Tab");
		var tabViewModel = env.TabScopeFactory.GetOrCreateTabViewModel(tabState);
		tabViewModel.EnsureLoaded();
		tabViewModel.IsLoaded.ShouldBeTrue();

		var targets = new List<(string Name, object Source, object Default, System.Reflection.PropertyInfo Property)>();
		foreach (var property in ReactiveStateReflection.GetReactiveProperties(typeof(TabStateModel), nameof(TabStateModel.DisplayName))) {
			targets.Add((property.Name, tabState, defaultTabState, property));
		}
		foreach (var property in ReactiveStateReflection.GetReactiveProperties(typeof(SearchStateModel))) {
			targets.Add(($"SearchState.{property.Name}", tabState.SearchState, defaultTabState.SearchState, property));
		}
		foreach (var property in ReactiveStateReflection.GetReactiveProperties(typeof(ViewerStateModel))) {
			targets.Add(($"ViewerState.{property.Name}", tabState.ViewerState, defaultTabState.ViewerState, property));
		}

		foreach (var (name, source, defaultState, property) in targets) {
			var value = ReactiveStateReflection.CreateDifferentValue(property, ReactiveStateReflection.GetValue(source, property));
			ReactiveStateReflection.SetValue(source, property, value);

			var defaultProperty = defaultState.GetType().GetProperty(property.Name);
			defaultProperty.ShouldNotBeNull($"{name} に対応する既定タブの状態がありません");
			ReactiveStateReflection.ValueEquals(value, ReactiveStateReflection.GetValue(defaultState, defaultProperty))
				.ShouldBeTrue($"{name} の変更が既定タブの状態へ同期されていません");
		}
	}

	/// <summary>
	/// 破棄済みの <see cref="TabViewModel"/> に対して <see cref="TabViewModel.EnsureLoaded"/> を呼んでも例外が発生せずロードも実行されないことを検証します。
	/// </summary>
	[Fact]
	public void EnsureLoaded_WhenDisposed_DoesNotThrowOrLoad() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Disposed Tab");
		var tabViewModel = env.TabScopeFactory.GetOrCreateTabViewModel(tabState);

		tabViewModel.Dispose();
		Should.NotThrow(() => tabViewModel.EnsureLoaded());

		tabViewModel.IsLoaded.ShouldBeFalse();
		tabViewModel.Content.Value.ShouldBeNull();
		env.GetTracker(tabState.TabId).FactoryCallCount.ShouldBe(0);
		env.GetTracker(tabState.TabId).ReloadCallCount.ShouldBe(0);
	}

	/// <summary>
	/// 未ロード状態でも表示名が同期されること、およびロード前後で <see cref="AppStateModel.DefaultTabState"/> が意図せず上書きされずロード後の変更のみ反映されることを検証します。
	/// </summary>
	[Fact]
	public void DisplayNameAndDefaultTabStateSync_BehaveCorrectlyBeforeAndAfterLazyLoad() {
		using var env = new TestEnvironment();
		var defaultTabState = env.StateStore.RootState.AppState.DefaultTabState;
		defaultTabState.LeftPaneWidth.Value = 300;
		defaultTabState.ActiveRepository.Value = RepositoryType.Album;

		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2", state => {
			state.LeftPaneWidth.Value = 180;
			state.ActiveRepository.Value = RepositoryType.Folder;
		});
		var windowState = env.CreateWindowState([tabState1, tabState2], tabState1.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var tab2 = vm.Tabs.First(t => t.TabState.TabId == tabState2.TabId);

		// 未ロード状態でも DisplayName は同期される
		tabState2.DisplayName.Value = "Renamed Lazy Tab";
		tab2.DisplayName.Value.ShouldBe("Renamed Lazy Tab");
		tab2.ToString().ShouldBe("Renamed Lazy Tab");

		// 未ロード状態での変更は DefaultTabState へ反映されない
		tabState2.LeftPaneWidth.Value = 210;
		tabState2.ActiveRepository.Value = RepositoryType.Album;
		tabState2.ActiveRepository.Value = RepositoryType.Folder;
		tabState2.SearchState.GroupKey.Value = GroupKey.Folder;
		tabState2.SearchState.GroupDirection.Value = System.ComponentModel.ListSortDirection.Ascending;
		tabState2.ViewerState.IsGroupJumpPaneOpen.Value = false;
		tabState2.ViewerState.GroupJumpPaneWidth.Value = 290;
		tabState2.AddressRepositorySortOrder.Value = AddressRepositorySortOrder.Count;
		tabState2.AddressRepositorySortOrder.Value = AddressRepositorySortOrder.NorthToSouth;
		tabState2.TagRepositorySortOrder.Value = TagRepositorySortOrder.Name;
		tabState2.TagRepositorySortOrder.Value = TagRepositorySortOrder.Count;
		tabState2.IsTagRepositoryGrouped.Value = false;
		tabState2.IsTagRepositoryGrouped.Value = true;
		tabState2.ShowViewHistoryDuplicates.Value = true;
		tabState2.ShowViewHistoryDuplicates.Value = false;
		defaultTabState.LeftPaneWidth.Value.ShouldBe(300);
		defaultTabState.ActiveRepository.Value.ShouldBe(RepositoryType.Album);
		defaultTabState.SearchState.GroupKey.Value.ShouldBe(GroupKey.None);
		defaultTabState.SearchState.GroupDirection.Value.ShouldBe(System.ComponentModel.ListSortDirection.Descending);
		defaultTabState.ViewerState.IsGroupJumpPaneOpen.Value.ShouldBeTrue();
		defaultTabState.ViewerState.GroupJumpPaneWidth.Value.ShouldBe(200);
		defaultTabState.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.NorthToSouth);
		defaultTabState.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Count);
		defaultTabState.IsTagRepositoryGrouped.Value.ShouldBeTrue();
		defaultTabState.ShowViewHistoryDuplicates.Value.ShouldBeFalse();

		// ロード直後も初期値で DefaultTabState を上書きしない（Skip(1) による保護）
		vm.SelectedTab.Value = tab2;
		tab2.IsLoaded.ShouldBeTrue();
		defaultTabState.LeftPaneWidth.Value.ShouldBe(300);
		defaultTabState.ActiveRepository.Value.ShouldBe(RepositoryType.Album);
		defaultTabState.SearchState.GroupKey.Value.ShouldBe(GroupKey.None);
		defaultTabState.SearchState.GroupDirection.Value.ShouldBe(System.ComponentModel.ListSortDirection.Descending);
		defaultTabState.ViewerState.IsGroupJumpPaneOpen.Value.ShouldBeTrue();
		defaultTabState.ViewerState.GroupJumpPaneWidth.Value.ShouldBe(200);
		defaultTabState.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.NorthToSouth);
		defaultTabState.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Count);
		defaultTabState.IsTagRepositoryGrouped.Value.ShouldBeTrue();

		// ロード後の変更は DefaultTabState へ同期される
		tabState2.LeftPaneWidth.Value = 260;
		tabState2.ActiveRepository.Value = RepositoryType.Album;
		tabState2.ActiveRepository.Value = RepositoryType.Folder;
		tabState2.SearchState.GroupKey.Value = GroupKey.CreationTime;
		tabState2.SearchState.GroupDirection.Value = System.ComponentModel.ListSortDirection.Descending;
		tabState2.ViewerState.IsGroupJumpPaneOpen.Value = true;
		tabState2.ViewerState.IsGroupJumpPaneOpen.Value = false;
		tabState2.ViewerState.GroupJumpPaneWidth.Value = 275;
		tabState2.AddressRepositorySortOrder.Value = AddressRepositorySortOrder.Count;
		tabState2.TagRepositorySortOrder.Value = TagRepositorySortOrder.Name;
		tabState2.IsTagRepositoryGrouped.Value = true;
		tabState2.IsTagRepositoryGrouped.Value = false;
		tabState2.ShowViewHistoryDuplicates.Value = true;
		defaultTabState.LeftPaneWidth.Value.ShouldBe(260);
		defaultTabState.ActiveRepository.Value.ShouldBe(RepositoryType.Folder);
		defaultTabState.SearchState.GroupKey.Value.ShouldBe(GroupKey.CreationTime);
		defaultTabState.SearchState.GroupDirection.Value.ShouldBe(System.ComponentModel.ListSortDirection.Descending);
		defaultTabState.ViewerState.IsGroupJumpPaneOpen.Value.ShouldBeFalse();
		defaultTabState.ViewerState.GroupJumpPaneWidth.Value.ShouldBe(275);
		defaultTabState.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.Count);
		defaultTabState.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Name);
		defaultTabState.IsTagRepositoryGrouped.Value.ShouldBeFalse();
		defaultTabState.ShowViewHistoryDuplicates.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 実 DI コンテナ上の <see cref="TabScopeFactory"/> において、<see cref="TabScopeFactory.GetOrCreateTabViewModel"/> 時点では
	/// <see cref="TabContentViewModel"/> が解決されず、<see cref="TabViewModel.EnsureLoaded"/> 時に解決・初期化され、
	/// タブ削除時にロード済み・未ロードを問わずスコープが破棄されることを検証します。
	/// </summary>
	[Fact]
	public void TabScopeFactory_Integration_DelaysContentResolutionUntilEnsureLoadedAndDisposesScopesOnRemove() {
		using var dbFactory = new SqliteTestDbFactory();
		var pathProvider = new StubAppPathProvider();
		try {
			var contentResolvedCount = 0;
			var services = new ServiceCollection();
			ConfigureCommonServices(services, dbFactory, pathProvider);

			// 実 DI コンテナの依存解決を使いつつ、TabContentViewModel の解決回数を計測できるようにラップする
			services.AddScoped<TabContentViewModel>(sp => {
				Interlocked.Increment(ref contentResolvedCount);
				return ActivatorUtilities.CreateInstance<TabContentViewModel>(sp);
			});

			using var rootProvider = services.BuildServiceProvider();
			var stateStore = rootProvider.GetRequiredService<IStateStore>();
			var tabScopeFactory = rootProvider.GetRequiredService<ITabScopeFactory>();

			var tabState1 = tabScopeFactory.CreateTabState("Integration Tab 1");
			var tabState2 = tabScopeFactory.CreateTabState("Integration Tab 2");

			var windowState = rootProvider.GetRequiredService<WindowStateModel>();
			windowState.TabIds.Add(tabState1.TabId);
			windowState.TabIds.Add(tabState2.TabId);
			stateStore.RootState.Windows.Add(windowState);

			var tab1 = tabScopeFactory.GetOrCreateTabViewModel(tabState1);
			var tab2 = tabScopeFactory.GetOrCreateTabViewModel(tabState2);

			// GetOrCreateTabViewModel 時点ではまだ TabContentViewModel も通知コンテキストも解決・設定されていない
			contentResolvedCount.ShouldBe(0);
			tab1.IsLoaded.ShouldBeFalse();
			tab2.IsLoaded.ShouldBeFalse();
			tabState1.ServiceProvider.GetRequiredService<NotificationContextProvider>().TargetWindowIdResolver.ShouldBeNull();
			tabState2.ServiceProvider.GetRequiredService<NotificationContextProvider>().TargetWindowIdResolver.ShouldBeNull();

			// tab1 のみ EnsureLoaded を実行
			tab1.EnsureLoaded();

			contentResolvedCount.ShouldBe(1);
			tab1.IsLoaded.ShouldBeTrue();
			tab1.Content.Value.ShouldNotBeNull();
			tab2.IsLoaded.ShouldBeFalse();
			tab2.Content.Value.ShouldBeNull();

			var resolver1 = tabState1.ServiceProvider.GetRequiredService<NotificationContextProvider>().TargetWindowIdResolver;
			resolver1.ShouldNotBeNull();
			resolver1().ShouldBe(windowState.WindowId);
			tabState2.ServiceProvider.GetRequiredService<NotificationContextProvider>().TargetWindowIdResolver.ShouldBeNull();

			var content1 = tab1.Content.Value;

			// ロード済みタブ・未ロードタブの双方を RootState.Tabs から削除し、どちらもスコープごと破棄されることを確認
			stateStore.RootState.Tabs.Remove(tabState1);
			stateStore.RootState.Tabs.Remove(tabState2);

			tab1.DisposeState.ShouldBe(DisposeState.Disposed);
			content1.DisposeState.ShouldBe(DisposeState.Disposed);
			tab2.DisposeState.ShouldBe(DisposeState.Disposed);

			Should.Throw<ObjectDisposedException>(() => tabState1.ServiceProvider.GetRequiredService<TabStateModel>());
			Should.Throw<ObjectDisposedException>(() => tabState2.ServiceProvider.GetRequiredService<TabStateModel>());
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// まだ読み込んでいないタブの検索条件も、タグを統合すると統合先のタグの条件に変わることを検証します。
	/// </summary>
	[Fact]
	public async Task TagMerged_ReplacesConditionsOfUnloadedTab() {
		using var dbFactory = new SqliteTestDbFactory();
		var pathProvider = new StubAppPathProvider();
		try {
			var services = new ServiceCollection();
			ConfigureCommonServices(services, dbFactory, pathProvider);
			await using var rootProvider = services.BuildServiceProvider();
			var tagsManager = rootProvider.GetRequiredService<ITagsManager>();
			await tagsManager.InitializeAsync();
			var source = (await tagsManager.CreateTagImmediatelyAsync(null, "neko", null, "", [])).ShouldNotBeNull();
			var target = (await tagsManager.CreateTagImmediatelyAsync(null, "cat", null, "", [])).ShouldNotBeNull();
			var tabScopeFactory = rootProvider.GetRequiredService<ITabScopeFactory>();
			var tab = tabScopeFactory.CreateTabState("Tab");
			tab.SearchState.SearchCondition.Add(new TagSearchCondition(tagsManager) { TagId = source.TagId, IsExcluded = true });

			(await tagsManager.MergeTagAsync(source, target)).ShouldBeTrue();

			var condition = tab.SearchState.SearchCondition.ShouldHaveSingleItem().ShouldBeOfType<TagSearchCondition>();
			(condition.TagId, condition.IsExcluded).ShouldBe((target.TagId, true));
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// 左端のアイコンで切り替えた中身と開閉の状態が、タブと新しいタブの既定に反映されることを検証します。
	/// </summary>
	[Fact]
	public void LeftPaneItems_RepositoryToggled_UpdateTabStateAndDefaultTabState() {
		using var env = new TestEnvironment();
		var defaultTabState = env.StateStore.RootState.AppState.DefaultTabState;
		var tabState = env.CreateTabState("Album Tab", state => state.ActiveRepository.Value = RepositoryType.Album);
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var content = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull();
		var leftPane = content.LeftPaneViewModel;

		// 表示名は固定の英語ではなく、表示言語のリソースから取得する
		leftPane.Items.Select(x => x.Name).ShouldBe([
			"Repository_Tab_Folder", "Repository_Tab_Album", "Repository_Tab_Tag", "Repository_Tab_Address", "Repository_Tab_History",
			"Sort_Header.Text", "Group_Header.Text", "Filter_Header.Text"
		]);
		GetOpenIndexes(leftPane).ShouldBe([1]);
		defaultTabState.ActiveRepository.Value.ShouldBe(RepositoryType.Folder);

		leftPane.Items[2].ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBe([2]);
		content.RepositorySelectorViewModel.SelectedRepositoryPane.Value.ShouldBeSameAs(content.RepositorySelectorViewModel.TagRepositoryViewModel);
		tabState.ActiveRepository.Value.ShouldBe(RepositoryType.Tag);
		defaultTabState.ActiveRepository.Value.ShouldBe(RepositoryType.Tag);

		// 下の段に何もないときに閉じると、左ペインごと隠れる
		leftPane.Items[2].ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBeEmpty();
		content.LeftPaneColumnWidth.Value.ShouldBe(0);
		tabState.IsLeftPaneOpen.Value.ShouldBeFalse();
		defaultTabState.IsLeftPaneOpen.Value.ShouldBeFalse();

		// Ctrl+B で開き直すと、閉じる前と同じ中身に戻る
		leftPane.ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBe([2]);
		content.LeftPaneColumnWidth.Value.ShouldBe(tabState.LeftPaneWidth.Value);
	}

	/// <summary>
	/// 左ペインを隠しているときに別のリポジトリを押すと、隠す前の中身を見せずに、切り替えてから開くことを検証します。
	/// </summary>
	[Fact]
	public void LeftPaneItems_RepositoryToggledWhileHidden_SwitchesBeforeOpening() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Hidden Tab", state => state.IsLeftPaneOpen.Value = false);
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var leftPane = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;
		RepositoryType? openedRepository = null;
		using var subscription = leftPane.IsOpen.Where(x => x).Subscribe(_ => openedRepository = tabState.ActiveRepository.Value);

		leftPane.Items[2].ToggleCommand.Execute(Unit.Default);

		openedRepository.ShouldBe(RepositoryType.Tag);
		GetOpenIndexes(leftPane).ShouldBe([2]);
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターのアイコンを押すと、上の段を開いたまま下の段に積まれ、もう一度押すと閉じることを検証します。
	/// 上の段だけを閉じて、下の段だけを残すこともできます。
	/// </summary>
	[Fact]
	public void LeftPaneItems_ConditionsToggled_StackBelowRepository() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Folder Tab");
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var leftPane = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;
		leftPane.Items.Select(x => x.StartsSection).ShouldBe([false, false, false, false, false, true, false, false]);

		leftPane.Items[5].ToggleCommand.Execute(Unit.Default);
		leftPane.Items[7].ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBe([0, 5, 7]);
		leftPane.Layout.Value.ShouldBe(new LeftPaneLayout(true, true, false, true));
		(tabState.IsSortPaneOpen.Value, tabState.IsGroupPaneOpen.Value, tabState.IsFilterPaneOpen.Value).ShouldBe((true, false, true));

		// リポジトリの切り替えは、下の段に影響しない
		leftPane.Items[2].ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBe([2, 5, 7]);

		// 上の段だけを閉じる
		leftPane.Items[2].ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBe([5, 7]);
		tabState.IsLeftPaneOpen.Value.ShouldBeTrue();
		tabState.IsRepositoryPaneOpen.Value.ShouldBeFalse();

		// 残りも閉じると、左ペインごと隠れる
		leftPane.Items[5].ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBe([7]);
		leftPane.Items[7].ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBeEmpty();
		tabState.IsLeftPaneOpen.Value.ShouldBeFalse();
		tabState.IsFilterPaneOpen.Value.ShouldBeFalse();

		// 閉じた上の段は、下の段のアイコンを押しても開かない
		leftPane.Items[6].ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBe([6]);
	}

	/// <summary>
	/// 上の段だけを閉じた状態で保存したタブは、開き直したときも下の段だけを出し、リポジトリのアイコンを押すと上の段が開くことを検証します。
	/// </summary>
	[Fact]
	public void LeftPane_RepositoryClosedInSavedState_OpensWithConditionsOnly() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Filter Only Tab", state => {
			state.IsRepositoryPaneOpen.Value = false;
			state.IsFilterPaneOpen.Value = true;
		});
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var leftPane = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;

		leftPane.Layout.Value.ShouldBe(new LeftPaneLayout(false, false, false, true));

		leftPane.Items[0].ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBe([0, 7]);
		tabState.IsRepositoryPaneOpen.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 左ペイン全体を隠しても、下の段に出していたものを覚えておき、表示し直すと、隠す前に出していたものがそのまま戻ることを検証します。
	/// </summary>
	[Fact]
	public void LeftPane_HiddenAndShownAgain_RestoresOpenItems() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Folder Tab", state => state.IsFilterPaneOpen.Value = true);
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var leftPane = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;
		GetOpenIndexes(leftPane).ShouldBe([0, 7]);

		leftPane.ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBeEmpty();
		leftPane.Layout.Value.ShouldBe(new LeftPaneLayout(false, false, false, false));
		tabState.IsFilterPaneOpen.Value.ShouldBeTrue();

		leftPane.ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBe([0, 7]);

		// 隠している間にアイコンを押すと、隠す前に出していたものに、押したものを足して開く
		leftPane.ToggleCommand.Execute(Unit.Default);
		leftPane.Items[5].ToggleCommand.Execute(Unit.Default);
		GetOpenIndexes(leftPane).ShouldBe([0, 5, 7]);
	}

	/// <summary>
	/// 下の段に出すものはタブごとに別で、ほかの開いているタブには影響せず、新しいタブの既定には反映されることを検証します。
	/// </summary>
	[Fact]
	public void LeftPaneItems_ConditionToggled_DoesNotAffectOtherTabs() {
		using var env = new TestEnvironment();
		var defaultTabState = env.StateStore.RootState.AppState.DefaultTabState;
		var tabState1 = env.CreateTabState("Tab 1");
		var tabState2 = env.CreateTabState("Tab 2");
		var windowState = env.CreateWindowState([tabState1, tabState2], tabState1.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var leftPane1 = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;
		vm.SelectedTab.Value = vm.Tabs.Last();
		var leftPane2 = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;

		leftPane1.Items[7].ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane1).ShouldBe([0, 7]);
		GetOpenIndexes(leftPane2).ShouldBe([0]);
		defaultTabState.IsFilterPaneOpen.Value.ShouldBeTrue();
	}

	/// <summary>
	/// どちらの段にも出すものがない状態で保存されたタブでは、左ペインを隠し、Ctrl+B で最後に見ていたリポジトリを開くことを検証します。
	/// </summary>
	[Fact]
	public void LeftPane_NothingOpenInSavedState_IsHiddenAndReopensRepository() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Tag Tab", state => {
			state.ActiveRepository.Value = RepositoryType.Tag;
			state.IsRepositoryPaneOpen.Value = false;
		});
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var leftPane = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().LeftPaneViewModel;
		leftPane.IsOpen.Value.ShouldBeFalse();

		leftPane.ToggleCommand.Execute(Unit.Default);

		GetOpenIndexes(leftPane).ShouldBe([2]);
	}

	/// <summary>
	/// 検索バーのボタンは、設定をオンにしたものだけを出し、左ペインの出し入れでは変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SearchBar_FollowsConfigOnly() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Folder Tab", state => state.IsFilterPaneOpen.Value = true);
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var content = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull();
		content.SearchBar.Value.ShouldBe(new SearchBarLayout(false, false, false));
		content.SearchBar.Value.HasItems.ShouldBeFalse();

		env.UiConfig.ShowFilterInSearchBar.Value = true;
		content.LeftPaneViewModel.Layout.Value.IsFilterOpen.ShouldBeTrue();
		content.SearchBar.Value.ShouldBe(new SearchBarLayout(false, false, true));
		content.SearchBar.Value.HasItems.ShouldBeTrue();

		content.LeftPaneViewModel.ToggleCommand.Execute(Unit.Default);
		content.LeftPaneViewModel.IsOpen.Value.ShouldBeFalse();
		content.SearchBar.Value.ShouldBe(new SearchBarLayout(false, false, true));

		env.UiConfig.ShowSortInSearchBar.Value = true;
		env.UiConfig.ShowFilterInSearchBar.Value = false;
		content.SearchBar.Value.ShouldBe(new SearchBarLayout(true, false, false));

		env.UiConfig.ShowGroupInSearchBar.Value = true;
		content.SearchBar.Value.ShouldBe(new SearchBarLayout(true, true, false));
	}

	/// <summary>
	/// 効いているフィルターの数が、フィルターを閉じていてもアイコンに出ることを検証します。
	/// </summary>
	[Fact]
	public void LeftPaneItems_ActiveCount_FollowsSelectedFilters() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Folder Tab");
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var content = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull();
		var items = content.LeftPaneViewModel.Items;
		items.ShouldAllBe(x => x.ActiveCount.Value == 0);

		env.SearchDefinitions.AddFilteringCondition();
		env.SearchDefinitions.AddFilteringCondition();
		foreach (var condition in content.FilterSelectorViewModel.FilteringConditions) {
			condition.ToggleCommand.Execute(Unit.Default);
		}

		items.Select(x => x.ActiveCount.Value).ShouldBe([0, 0, 0, 0, 0, 0, 0, 2]);
	}

	/// <summary>
	/// 左端のアイコンのうち、開いている印の付いたものの番号を返します。
	/// </summary>
	/// <param name="leftPane">対象の左ペイン。</param>
	/// <returns>上から数えた番号（0 から）。</returns>
	private static int[] GetOpenIndexes(LeftPaneViewModel leftPane) {
		return [.. Enumerable.Range(0, leftPane.Items.Length).Where(x => leftPane.Items[x].IsOpen.Value)];
	}

	/// <summary>
	/// 実 DI コンテナで構築された <see cref="ViewerSelectorViewModel"/> および <see cref="RepositorySelectorViewModel"/> が
	/// <see cref="TabStateModel"/> に応じた正しい種別列挙値を保持し、選択変更時に追従・同期することを検証します。
	/// </summary>
	[Fact]
	public void SelectorViewModels_ExposeMatchingEnumTypesAndSyncWithTabState() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Selector Tab", state => {
			state.ViewerState.ActiveViewer.Value = ViewerType.Detail;
			state.ActiveRepository.Value = RepositoryType.Album;
		});
		var windowState = env.CreateWindowState([tabState], tabState.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var tab = vm.SelectedTab.Value;
		tab.ShouldNotBeNull();
		var content = tab.Content.Value;
		content.ShouldNotBeNull();

		// ViewerSelectorViewModel の初期値・各ビューア種別・切り替え追従を確認
		var viewerSelector = content.ViewerSelectorViewModel;
		viewerSelector.WrapViewerViewModel.ViewerType.ShouldBe(ViewerType.Wrap);
		viewerSelector.ListViewerViewModel.ViewerType.ShouldBe(ViewerType.List);
		viewerSelector.DetailViewerViewModel.ViewerType.ShouldBe(ViewerType.Detail);
		viewerSelector.MapViewerViewModel.ViewerType.ShouldBe(ViewerType.Map);

		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.DetailViewerViewModel);
		viewerSelector.SelectedViewerPane.Value.ViewerType.ShouldBe(ViewerType.Detail);

		// 数字キーの評価は押した順に保存するためビューア間で共有し、地図では使えないことを確認
		var rateShortcut = viewerSelector.DetailViewerViewModel.RateShortcut.ShouldNotBeNull();
		viewerSelector.WrapViewerViewModel.RateShortcut.ShouldBeSameAs(rateShortcut);
		viewerSelector.ListViewerViewModel.RateShortcut.ShouldBeSameAs(rateShortcut);
		viewerSelector.MapViewerViewModel.RateShortcut.ShouldBeNull();

		foreach (var pane in new ViewerPaneViewModelBase[] {
			viewerSelector.WrapViewerViewModel,
			viewerSelector.ListViewerViewModel,
			viewerSelector.DetailViewerViewModel,
			viewerSelector.MapViewerViewModel
		}) {
			viewerSelector.SelectedViewerPane.Value = pane;
			viewerSelector.SelectedViewerPane.Value.ViewerType.ShouldBe(pane.ViewerType);
			tabState.ViewerState.ActiveViewer.Value.ShouldBe(pane.ViewerType);
		}

		// RepositorySelectorViewModel の初期値・各リポジトリ種別・状態への追従を確認
		var repoSelector = content.RepositorySelectorViewModel;
		repoSelector.FolderRepositoryViewModel.RepositoryType.ShouldBe(RepositoryType.Folder);
		repoSelector.AlbumRepositoryViewModel.RepositoryType.ShouldBe(RepositoryType.Album);

		repoSelector.SelectedRepositoryPane.Value.ShouldBeSameAs(repoSelector.AlbumRepositoryViewModel);
		repoSelector.SelectedRepositoryPane.Value.RepositoryType.ShouldBe(RepositoryType.Album);

		tabState.ActiveRepository.Value = RepositoryType.Folder;
		repoSelector.SelectedRepositoryPane.Value.ShouldBeSameAs(repoSelector.FolderRepositoryViewModel);

		tabState.ActiveRepository.Value = RepositoryType.Address;
		repoSelector.SelectedRepositoryPane.Value.ShouldBeSameAs(repoSelector.AddressRepositoryViewModel);

		tabState.ActiveRepository.Value = RepositoryType.History;
		repoSelector.SelectedRepositoryPane.Value.ShouldBeSameAs(repoSelector.ViewHistoryRepositoryViewModel);

		tabState.ActiveRepository.Value = RepositoryType.Album;
		repoSelector.SelectedRepositoryPane.Value.ShouldBeSameAs(repoSelector.AlbumRepositoryViewModel);
		repoSelector.SelectedRepositoryPane.Value.RepositoryType.ShouldBe(RepositoryType.Album);
	}

	/// <summary>
	/// 設定で隠したビューが切り替えボタンに出ず、隠したビューのまま保存されていたタブは、一覧のビューで開くことを検証します。
	/// </summary>
	/// <param name="hidesGrid">グリッドも隠すかどうか。</param>
	/// <param name="expectedViewer">代わりに開くビュー。</param>
	[Theory]
	[InlineData(false, ViewerType.Wrap)]
	[InlineData(true, ViewerType.List)]
	public void ViewerSelector_SavedViewerIsHidden_OpensFileListViewer(bool hidesGrid, ViewerType expectedViewer) {
		using var env = new TestEnvironment();
		env.UiConfig.ShowMapViewer.Value = false;
		env.UiConfig.ShowWrapViewer.Value = !hidesGrid;
		var tabState = env.CreateTabState("Hidden Viewer Tab", state => state.ViewerState.ActiveViewer.Value = ViewerType.Map);
		var windowState = env.CreateWindowState([tabState], tabState.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var viewerSelector = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().ViewerSelectorViewModel;

		viewerSelector.SelectedViewerPane.Value.ViewerType.ShouldBe(expectedViewer);
		viewerSelector.SelectedViewerPane.Value.IsSelected.Value.ShouldBeTrue();
		viewerSelector.MapViewerViewModel.IsSelected.Value.ShouldBeFalse();
		tabState.ViewerState.ActiveViewer.Value.ShouldBe(expectedViewer);
		ViewerType[] expectedButtons = hidesGrid
			? [ViewerType.List, ViewerType.Detail, ViewerType.Calendar]
			: [ViewerType.Wrap, ViewerType.List, ViewerType.Detail, ViewerType.Calendar];
		viewerSelector.VisibleViewerPaneViewModels.Select(x => x.ViewerType).ShouldBe(expectedButtons);
	}

	/// <summary>
	/// 表示中のビューを隠すと一覧のビューに切り替わり、新しいタブの既定も変わること、
	/// 表示に戻すとボタンが元の並び順に戻り、表示中のビューは変わらないことを検証します。
	/// </summary>
	[Fact]
	public void ViewerSelector_HidingAndShowingViewers_UpdatesButtonsAndSelection() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Viewer Visibility Tab");
		var windowState = env.CreateWindowState([tabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var viewerSelector = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().ViewerSelectorViewModel;
		viewerSelector.VisibleViewerPaneViewModels.ShouldBe(viewerSelector.ViewerPaneViewModels);
		viewerSelector.SelectedViewerPane.Value = viewerSelector.DetailViewerViewModel;
		// 切り替え先がボタンにない瞬間があると、画面の選択が外れてしまう
		var isAlwaysSelectable = true;
		using var subscription = viewerSelector.SelectedViewerPane
			.Subscribe(x => isAlwaysSelectable &= viewerSelector.VisibleViewerPaneViewModels.Contains(x));

		// 表示していないビューを隠しても、表示中のビューは変わらない
		env.UiConfig.ShowMapViewer.Value = false;
		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.DetailViewerViewModel);
		viewerSelector.VisibleViewerPaneViewModels.Select(x => x.ViewerType)
			.ShouldBe([ViewerType.Wrap, ViewerType.List, ViewerType.Detail, ViewerType.Calendar]);

		env.UiConfig.ShowDetailViewer.Value = false;
		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.WrapViewerViewModel);
		tabState.ViewerState.ActiveViewer.Value.ShouldBe(ViewerType.Wrap);
		env.StateStore.RootState.AppState.DefaultTabState.ViewerState.ActiveViewer.Value.ShouldBe(ViewerType.Wrap);

		env.UiConfig.ShowWrapViewer.Value = false;
		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.ListViewerViewModel);
		viewerSelector.VisibleViewerPaneViewModels.Select(x => x.ViewerType).ShouldBe([ViewerType.List, ViewerType.Calendar]);

		// 設定ファイルを直接書き換えるなどして両方を隠しても、グリッドが残る
		env.UiConfig.ShowListViewer.Value = false;
		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.WrapViewerViewModel);
		viewerSelector.VisibleViewerPaneViewModels.Select(x => x.ViewerType).ShouldBe([ViewerType.Wrap, ViewerType.Calendar]);

		env.UiConfig.ShowMapViewer.Value = true;
		env.UiConfig.ShowDetailViewer.Value = true;
		env.UiConfig.ShowWrapViewer.Value = true;
		env.UiConfig.ShowListViewer.Value = true;
		viewerSelector.VisibleViewerPaneViewModels.ShouldBe(viewerSelector.ViewerPaneViewModels);
		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.WrapViewerViewModel);
		isAlwaysSelectable.ShouldBeTrue();
	}

	/// <summary>
	/// 評価列の幅が星 5 つの収まらない値で保存されていても、最小幅まで広げて表示し、
	/// それより広い保存済みの幅はそのまま使うことを検証します。
	/// </summary>
	/// <param name="savedWidth">保存済みの評価列の幅。</param>
	/// <param name="expectedWidth">実際に表示する幅。</param>
	[Theory]
	[InlineData(60, ListViewerViewModel.MinRateColumnWidth)]
	[InlineData(140, 140)]
	public void ListViewer_RateColumn_ShowsAtLeastFiveStars(double savedWidth, double expectedWidth) {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Rate Column Tab", state => {
			state.ViewerState.GetOrCreateColumnState(ListViewerColumnIds.Rate).Width.Value = savedWidth;
		});
		var windowState = env.CreateWindowState([tabState], tabState.TabId);

		using var vm = env.CreateMainWindowViewModel(windowState);
		var listViewer = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().ViewerSelectorViewModel.ListViewerViewModel;

		listViewer.RateColumn.EffectiveWidth.Value.ShouldBe(expectedWidth);
	}

	/// <summary>
	/// 表示する項目の設定を変えると、開いているタブの詳細ペインとグリッドのカードにすぐ反映されることを検証します。
	/// </summary>
	[Fact]
	public void DisplayItemsChanged_UpdatesOpenTab() {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Open Tab");
		using var vm = env.CreateMainWindowViewModel(env.CreateWindowState([tabState], tabState.TabId));
		var content = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull();
		var detail = content.DetailSelectorViewModel;
		var grid = content.ViewerSelectorViewModel.WrapViewerViewModel;
		detail.ShowsTagsPane.Value.ShouldBeTrue();
		grid.CardLayout.Value.InfoRows.ShouldBe(DisplayItemCatalog.DefaultInfoRows);

		env.DisplayItemsConfig.DetailPaneItems.Value = [new(DisplayItemIds.FileName)];
		env.DisplayItemsConfig.InfoRows.Value = [[new(DisplayItemIds.FileSize)]];

		detail.ShowsTagsPane.Value.ShouldBeFalse();
		detail.PropertiesViewModel.Sections.Value.ShouldHaveSingleItem().Items.ShouldBe([DisplayItemIds.FileName]);
		grid.CardLayout.Value.InfoRows.ShouldHaveSingleItem().ShouldBe([DisplayItemIds.FileSize]);

		env.DisplayItemsConfig.DetailPaneItems.Value = null;
		detail.ShowsTagsPane.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 詳細ペインに説明文を入力したまま、アプリの終了処理が始まった場合やタブを閉じた場合に、入力した内容を保存することを検証します。
	/// </summary>
	/// <param name="closesTab">タブを閉じる場合は <c>true</c>、アプリを終了する場合は <c>false</c>。</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Closing_WhileEditingDescription_SavesInput(bool closesTab) {
		using var env = new TestEnvironment();
		var tabState = env.CreateTabState("Editing Tab");
		var otherTabState = env.CreateTabState("Not Loaded Tab");
		var windowState = env.CreateWindowState([tabState, otherTabState], tabState.TabId);
		using var vm = env.CreateMainWindowViewModel(windowState);
		var detail = vm.SelectedTab.Value.ShouldNotBeNull().Content.Value.ShouldNotBeNull().DetailSelectorViewModel;
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Id).Returns(1);
		file.SetupGet(x => x.FilePath).Returns("file.jpg");
		file.SetupGet(x => x.Description).Returns("AAA");
		file.SetupGet(x => x.Tags).Returns([]);
		file.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		file.Setup(x => x.UpdateDescriptionAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
		detail.TargetFiles.Value = [file.Object];
		detail.PropertiesViewModel.Description.Value = "typed";

		if (closesTab) {
			env.StateStore.RootState.Tabs.Remove(tabState);
		} else {
			env.TabScopeFactory.SavePendingEdits();
		}

		file.Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
	}

	/// <summary>
	/// DI コンテナへテスト用の共通サービス群を登録します。
	/// </summary>
	/// <param name="services">登録先のサービスコレクション。</param>
	/// <param name="dbFactory">テスト用 DB ファクトリ。</param>
	/// <param name="pathProvider">テスト用パスプロバイダー。</param>
	private static void ConfigureCommonServices(
		ServiceCollection services,
		SqliteTestDbFactory dbFactory,
		StubAppPathProvider pathProvider) {
		services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));

		global::MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.ViewModels.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.Store.DIRegistration.AddGeneratedServices(services);

		services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(dbFactory);
		services.AddSingleton<IAppPathProvider>(pathProvider);
		services.AddSingleton<IStringProvider, StubStringProvider>();

		var uiDispatcherMock = new Mock<IUiDispatcher>();
		uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			a();
			return Task.CompletedTask;
		});
		uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		services.AddSingleton(uiDispatcherMock.Object);

		var locationFactoryMock = new Mock<ILocationFactory>();
		locationFactoryMock.Setup(x => x.Create(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double?>()))
			.Returns<double, double, double?>((lat, lon, alt) => {
				var loc = new Mock<ILocation>();
				loc.Setup(l => l.Latitude).Returns(lat);
				loc.Setup(l => l.Longitude).Returns(lon);
				loc.Setup(l => l.Altitude).Returns(alt);
				return loc.Object;
			});
		services.AddSingleton(locationFactoryMock.Object);

		var appEnvMock = new Mock<IAppEnvironmentService>();
		appEnvMock.Setup(x => x.IsUnpackaged).Returns(true);
		services.AddSingleton(appEnvMock.Object);

		var appUpdateMock = new Mock<IAppUpdateService>();
		appUpdateMock.Setup(x => x.AvailableUpdate).Returns(new ReactiveProperty<AppUpdateInfo?>(null));
		services.AddSingleton(appUpdateMock.Object);

		services.AddSingleton(new Mock<IFilePickerService>().Object);
		services.AddSingleton(new Mock<IClipboardService>().Object);
		// ステータスバーのエラー件数バッジが参照するアプリ内ログバッファ（アプリでは起動時にロガーと共有して登録する）
		services.AddSingleton<IAppLogBuffer>(_ => new AppLogBuffer());
		services.AddTransient(_ => new Mock<IPdfDocumentOperator>().Object);
	}

	/// <summary>
	/// コンストラクタからの直接テスト用 DI 環境・トラッキング用 <see cref="ITabScopeFactory"/> を提供するテストフィクスチャ。
	/// </summary>
	private sealed class TestEnvironment : IDisposable {
		private readonly SqliteTestDbFactory _dbFactory = new();
		private readonly StubAppPathProvider _pathProvider = new();
		private readonly ServiceProvider _rootProvider;
		private readonly List<IServiceScope> _windowScopes = [];

		/// <summary>
		/// <see cref="TestEnvironment"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		public TestEnvironment() {
			var services = new ServiceCollection();
			ConfigureCommonServices(services, this._dbFactory, this._pathProvider);
			this._rootProvider = services.BuildServiceProvider();
			this.StateStore = this._rootProvider.GetRequiredService<IStateStore>();
			this.TabScopeFactory = new TrackingTabScopeFactory(this._rootProvider, this.StateStore);
		}

		/// <summary>
		/// アプリケーション状態ストアを取得します。
		/// </summary>
		public IStateStore StateStore {
			get;
		}

		/// <summary>
		/// UI 設定を取得します。
		/// </summary>
		public UiConfigModel UiConfig {
			get {
				return this._rootProvider.GetRequiredService<UiConfigModel>();
			}
		}

		/// <summary>
		/// フィルターなどの検索条件の定義を取得します。
		/// </summary>
		public SearchDefinitionsConfigModel SearchDefinitions {
			get {
				return this._rootProvider.GetRequiredService<SearchDefinitionsConfigModel>();
			}
		}

		/// <summary>
		/// 表示する項目の設定を取得します。
		/// </summary>
		public DisplayItemsConfigModel DisplayItemsConfig {
			get {
				return this._rootProvider.GetRequiredService<DisplayItemsConfigModel>();
			}
		}

		/// <summary>
		/// 呼び出し回数を追跡可能なテスト用 <see cref="ITabScopeFactory"/> を取得します。
		/// </summary>
		public TrackingTabScopeFactory TabScopeFactory {
			get;
		}

		/// <summary>
		/// 指定されたタブIDの生成・リロード回数トラッカーを取得します。
		/// </summary>
		/// <param name="tabId">タブID。</param>
		/// <returns>トラッカーインスタンス。</returns>
		public TabLoadTracker GetTracker(Guid tabId) {
			return this.TabScopeFactory.GetTracker(tabId);
		}

		/// <summary>
		/// 新しい <see cref="TabStateModel"/> を生成し、<see cref="RootStateModel.Tabs"/> へ登録します。
		/// </summary>
		/// <param name="displayName">タブ表示名。</param>
		/// <param name="configure">追加設定用デリゲート。</param>
		/// <returns>生成されたタブ状態モデル。</returns>
		public TabStateModel CreateTabState(string displayName, Action<TabStateModel>? configure = null) {
			var tabState = this.TabScopeFactory.CreateTabState(displayName);
			configure?.Invoke(tabState);
			return tabState;
		}

		/// <summary>
		/// 新しい <see cref="WindowStateModel"/> を生成し、<see cref="RootStateModel.Windows"/> へ登録します。
		/// </summary>
		/// <param name="tabs">ウィンドウに属するタブ状態一覧。</param>
		/// <param name="selectedTabId">選択中タブID。</param>
		/// <returns>生成されたウィンドウ状態モデル。</returns>
		public WindowStateModel CreateWindowState(IEnumerable<TabStateModel> tabs, Guid? selectedTabId) {
			var windowState = this._rootProvider.GetRequiredService<WindowStateModel>();
			foreach (var tab in tabs) {
				windowState.TabIds.Add(tab.TabId);
			}
			windowState.SelectedTabId.Value = selectedTabId;
			this.StateStore.RootState.Windows.Add(windowState);
			return windowState;
		}

		/// <summary>
		/// 指定されたウィンドウ状態に対応する <see cref="MainWindowViewModel"/> を構築します。
		/// </summary>
		/// <param name="windowState">ウィンドウ状態モデル。</param>
		/// <returns>構築された <see cref="MainWindowViewModel"/>。</returns>
		public MainWindowViewModel CreateMainWindowViewModel(WindowStateModel windowState) {
			var windowScope = this._rootProvider.CreateScope();
			this._windowScopes.Add(windowScope);

			var provider = windowScope.ServiceProvider.GetRequiredService<WindowStateProvider>();
			provider.State = windowState;

			var notifContext = windowScope.ServiceProvider.GetRequiredService<NotificationContextProvider>();
			notifContext.TargetWindowIdResolver = () => windowState.WindowId;

			return ActivatorUtilities.CreateInstance<MainWindowViewModel>(windowScope.ServiceProvider, this.TabScopeFactory);
		}

		/// <summary>
		/// テストリソースと一時ファイルをすべて解放します。
		/// </summary>
		public void Dispose() {
			this.TabScopeFactory.Dispose();
			foreach (var windowScope in this._windowScopes) {
				windowScope.Dispose();
			}
			this._rootProvider.Dispose();
			this._dbFactory.Dispose();
			this._pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// タブごとの <see cref="TabContentViewModel"/> 生成回数と <see cref="TabContentViewModel.Reload"/> 実行回数を記録するトラッカー。
	/// </summary>
	private sealed class TabLoadTracker {
		/// <summary>
		/// <see cref="TabContentViewModel"/> ファクトリが呼ばれた回数を取得または設定します。
		/// </summary>
		public int FactoryCallCount {
			get;
			set;
		}

		/// <summary>
		/// <see cref="TabContentViewModel.Reload"/> が呼ばれた回数を取得または設定します。
		/// </summary>
		public int ReloadCallCount {
			get;
			set;
		}
	}

	/// <summary>
	/// <see cref="TabContentViewModel.Reload"/> の実行回数を計測し、非同期DBクエリを抑止するテスト用サブクラス。
	/// </summary>
	private sealed class TrackingTabContentViewModel(
		TabStateModel tabState,
		ViewerSelectorViewModel viewerSelectorViewModel,
		FilterSelectorViewModel filterSelectorViewModel,
		SortSelectorViewModel sortSelectorViewModel,
		GroupSelectorViewModel groupSelectorViewModel,
		DetailSelectorViewModel detailSelectorViewModel,
		RepositorySelectorViewModel repositorySelectorViewModel,
		StatusBarViewModel statusBarViewModel,
		LeftPaneViewModel leftPaneViewModel,
		NavigationMenuViewModel navigationMenuViewModel,
		UiConfigModel uiConfig,
		TabLoadTracker tracker)
		: TabContentViewModel(
			tabState,
			viewerSelectorViewModel,
			filterSelectorViewModel,
			sortSelectorViewModel,
			groupSelectorViewModel,
			detailSelectorViewModel,
			repositorySelectorViewModel,
			statusBarViewModel,
			leftPaneViewModel,
			navigationMenuViewModel,
			uiConfig) {
		/// <inheritdoc />
		public override void Reload() {
			tracker.ReloadCallCount++;
		}
	}

	/// <summary>
	/// タブ生成・初回ロード・破棄の呼び出し回数を決定論的に検証するためのテスト用 <see cref="ITabScopeFactory"/> 実装。
	/// </summary>
	private sealed class TrackingTabScopeFactory : DisposableBase, ITabScopeFactory {
		private readonly IServiceProvider _rootServiceProvider;
		private readonly IStateStore _stateStore;
		private readonly ConcurrentDictionary<Guid, TabViewModel> _tabViewModels = new();
		private readonly ConcurrentDictionary<Guid, TabLoadTracker> _trackers = new();

		/// <summary>
		/// <see cref="TrackingTabScopeFactory"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="rootServiceProvider">ルートサービスプロバイダー。</param>
		/// <param name="stateStore">アプリケーション状態ストア。</param>
		public TrackingTabScopeFactory(IServiceProvider rootServiceProvider, IStateStore stateStore) {
			this._rootServiceProvider = rootServiceProvider;
			this._stateStore = stateStore;

			this._stateStore.RootState.Tabs.ObserveRemove()
				.Subscribe(x => this.OnTabStateRemoved(x.Value))
				.AddTo(this.CompositeDisposable);
		}

		/// <summary>
		/// 指定されたタブIDのロードトラッカーを取得または作成します。
		/// </summary>
		/// <param name="tabId">タブID。</param>
		/// <returns>ロードトラッカー。</returns>
		public TabLoadTracker GetTracker(Guid tabId) {
			return this._trackers.GetOrAdd(tabId, _ => new TabLoadTracker());
		}

		/// <inheritdoc />
		public TabStateModel CreateTabState(string? displayName = null) {
			var scope = this._rootServiceProvider.CreateScope();
			try {
				var tabState = scope.ServiceProvider.GetRequiredService<TabStateModel>();
				if (string.IsNullOrWhiteSpace(displayName)) {
					for (var num = 1; true; num++) {
						var candidateName = $"Tab {num}";
						if (this._stateStore.RootState.Tabs.All(t => t.DisplayName.Value != candidateName)) {
							tabState.DisplayName.Value = candidateName;
							break;
						}
					}
				} else {
					tabState.DisplayName.Value = displayName;
				}

				tabState.ApplyDefaultState(this._stateStore.RootState.AppState.DefaultTabState);
				this._stateStore.RootState.Tabs.Add(tabState);
				return tabState;
			} catch {
				scope.Dispose();
				throw;
			}
		}

		/// <inheritdoc />
		public TabViewModel GetOrCreateTabViewModel(TabStateModel tabState) {
			if (this._tabViewModels.TryGetValue(tabState.TabId, out var existing)) {
				return existing;
			}

			var tabViewModel = new TabViewModel(tabState, this._stateStore, () => {
				var tracker = this.GetTracker(tabState.TabId);
				tracker.FactoryCallCount++;
				return ActivatorUtilities.CreateInstance<TrackingTabContentViewModel>(tabState.ServiceProvider, tracker);
			});
			this._tabViewModels[tabState.TabId] = tabViewModel;
			return tabViewModel;
		}

		/// <inheritdoc />
		public void SavePendingEdits() {
			foreach (var tabViewModel in this._tabViewModels.Values) {
				tabViewModel.Content.Value?.SavePendingEdits();
			}
		}

		/// <summary>
		/// タブ削除時に対応する <see cref="TabViewModel"/> とタブスコープを破棄します。
		/// </summary>
		/// <param name="tabState">削除されたタブ状態モデル。</param>
		private void OnTabStateRemoved(TabStateModel tabState) {
			if (this._tabViewModels.TryRemove(tabState.TabId, out var viewModel)) {
				viewModel.Dispose();
			}
			(tabState.ServiceProvider as IDisposable)?.Dispose();
		}

		/// <inheritdoc />
		protected override void Dispose(bool disposing) {
			if (disposing) {
				foreach (var kvp in this._tabViewModels) {
					kvp.Value.Dispose();
				}
				this._tabViewModels.Clear();

				foreach (var tabState in this._stateStore.RootState.Tabs) {
					(tabState.ServiceProvider as IDisposable)?.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}

	/// <summary>
	/// テストスレッド上で同期的にコールバックを実行するインライン同期コンテキスト。
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		/// <inheritdoc />
		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}