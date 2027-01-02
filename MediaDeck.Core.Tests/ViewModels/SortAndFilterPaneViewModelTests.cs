using System.ComponentModel;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.Sort;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.State;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.ViewModels.Panes.SortPanes;

using Microsoft.Extensions.DependencyInjection;

using Moq;

using R3;

using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// サイドペイン用 <see cref="SortSelectorViewModel"/> および <see cref="FilterSelectorViewModel"/> の単体テスト。
/// </summary>
public sealed class SortAndFilterPaneViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="SortAndFilterPaneViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SortAndFilterPaneViewModelTests() {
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
	/// <see cref="SortSelectorViewModel"/> がソート方向名と選択条件の概要テキストを条件変更・項目変更に追従して更新することを検証します。
	/// </summary>
	[Fact]
	public void SortSelectorViewModel_UpdatesDirectionAndSummary() {
		using var env = new TestEnvironment();
		env.SearchDefinitions.SortConditions.Clear();
		var cond1 = env.SearchDefinitions.AddSortCondition();
		cond1.DisplayName.Value = "Custom 1";
		cond1.AddSortItemObject(SortItemKey.Rate, ListSortDirection.Descending);

		var cond2 = env.SearchDefinitions.AddSortCondition();
		cond2.DisplayName.Value = "Custom 2";

		env.TabState.SearchState.CurrentSortCondition.Value = cond1.Id;
		env.TabState.SearchState.SortDirection.Value = ListSortDirection.Ascending;

		using var selector = new SortSelector(env.TabState, env.SearchDefinitions, new SearchConditionNotificationDispatcher());
		using var vm = new SortSelectorViewModel(selector, new Mock<IStateStore>().Object, env.StringProvider, TestCustomProperties.CreateManager());

		vm.CurrentConditionName.Value.ShouldBe("Custom 1");
		vm.DirectionDisplayName.Value.ShouldBe("Sort_Direction_Ascending");
		vm.CurrentConditionSummary.Value.ShouldBe("SortItemKey_Rate (Sort_Direction_Descending)");

		// ソート方向の反転
		vm.Direction.Value = ListSortDirection.Descending;
		vm.DirectionDisplayName.Value.ShouldBe("Sort_Direction_Descending");

		// 同一条件への項目追加に追従すること
		cond1.AddSortItemObject(SortItemKey.FilePath, ListSortDirection.Ascending);
		vm.CurrentConditionSummary.Value.ShouldBe("SortItemKey_Rate (Sort_Direction_Descending) → SortItemKey_FilePath (Sort_Direction_Ascending)");

		// 別の空条件へ切替
		var sortConditions = (IList<SortConditionViewModel>)vm.SortConditions;
		vm.CurrentCondition.Value = sortConditions[1];
		vm.CurrentConditionSummary.Value.ShouldBe("SortManager_NoSortItemsSummary");

		// 未選択へ切替
		vm.CurrentCondition.Value = null;
		vm.CurrentConditionSummary.Value.ShouldBeNull();
		vm.CurrentConditionName.Value.ShouldBe("SortItemKey_RegisteredTime");
	}

	/// <summary>
	/// <see cref="FilterSelectorViewModel"/> が空状態、選択件数、クリアコマンド、および各条件の要約・ツールチップを正しく管理することを検証します。
	/// </summary>
	[Fact]
	public void FilterSelectorViewModel_TracksEmptySelectedCountClearAndTooltips() {
		using var env = new TestEnvironment();
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, new SearchConditionNotificationDispatcher());
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());

		vm.IsEmpty.Value.ShouldBeTrue();
		vm.SelectedCount.Value.ShouldBe(0);
		vm.HasSelectedConditions.Value.ShouldBeFalse();

		var filter1 = env.SearchDefinitions.AddFilteringCondition();
		filter1.DisplayName.Value = "Favorites";
		filter1.FilterItemObjects.Add(new RateFilterItemObject { Rate = 4, SearchType = SearchTypeComparison.GreaterThanOrEqual });

		var filter2 = env.SearchDefinitions.AddFilteringCondition();
		filter2.DisplayName.Value = "Photos";
		filter2.FilterItemObjects.Add(new MediaTypeFilterItemObject { MediaType = MediaType.Image });
		filter2.FilterItemObjects.Add(new ExistsFilterItemObject { Exists = true });

		var filteringConditions = (IList<FilteringConditionViewModel>)vm.FilteringConditions;
		vm.IsEmpty.Value.ShouldBeFalse();
		filteringConditions.Count.ShouldBe(2);

		var condVm1 = filteringConditions[0];
		var condVm2 = filteringConditions[1];

		condVm1.ItemCount.Value.ShouldBe(1);
		condVm1.SummaryText.Value.ShouldBe("FilterItem_Rate_GreaterThanOrEqual:4");
		condVm1.DetailTooltip.Value.ShouldBe("• FilterItem_Rate_GreaterThanOrEqual:4");

		condVm2.ItemCount.Value.ShouldBe(2);
		condVm2.SummaryText.Value.ShouldBe("Common_TextAndMoreCountFormat:FilterItem_MediaType_Image,1");
		condVm2.DetailTooltip.Value.ShouldBe($"• FilterItem_MediaType_Image{Environment.NewLine}• FilterItem_Exists_True");

		// 複数選択
		condVm1.ToggleCommand.Execute(Unit.Default);
		condVm2.ToggleCommand.Execute(Unit.Default);
		vm.SelectedCount.Value.ShouldBe(2);
		vm.HasSelectedConditions.Value.ShouldBeTrue();

		// 全解除コマンド
		vm.ClearSelectionCommand.Execute(Unit.Default);
		vm.SelectedCount.Value.ShouldBe(0);
		vm.HasSelectedConditions.Value.ShouldBeFalse();
		filteringConditions.ShouldAllBe(x => !x.IsSelected.Value);

		// 条件全削除で空状態へ戻る
		env.SearchDefinitions.FilteringConditions.Clear();
		vm.IsEmpty.Value.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="SearchDefinitionsConfigModel"/> 側での条件移動時にサイドペインの表示順がリアルタイム更新され、選択状態が維持されることを検証します。
	/// </summary>
	[Fact]
	public void SortAndFilterSelectors_FollowReorderingAndPreserveSelection() {
		using var env = new TestEnvironment();
		env.SearchDefinitions.SortConditions.Clear();

		var sort1 = env.SearchDefinitions.AddSortCondition();
		sort1.DisplayName.Value = "Sort 1";
		var sort2 = env.SearchDefinitions.AddSortCondition();
		sort2.DisplayName.Value = "Sort 2";
		var sort3 = env.SearchDefinitions.AddSortCondition();
		sort3.DisplayName.Value = "Sort 3";
		env.TabState.SearchState.CurrentSortCondition.Value = sort2.Id;

		var filter1 = env.SearchDefinitions.AddFilteringCondition();
		filter1.DisplayName.Value = "Filter 1";
		var filter2 = env.SearchDefinitions.AddFilteringCondition();
		filter2.DisplayName.Value = "Filter 2";
		var filter3 = env.SearchDefinitions.AddFilteringCondition();
		filter3.DisplayName.Value = "Filter 3";
		env.TabState.SearchState.CurrentFilteringConditions.Value = [filter1.Id, filter3.Id];

		var dispatcher = new SearchConditionNotificationDispatcher();
		using var sortSelector = new SortSelector(env.TabState, env.SearchDefinitions, dispatcher);
		using var sortVm = new SortSelectorViewModel(sortSelector, new Mock<IStateStore>().Object, env.StringProvider, TestCustomProperties.CreateManager());

		using var filterSelector = new FilterSelector(env.TabState, env.SearchDefinitions, dispatcher);
		using var filterVm = new FilterSelectorViewModel(filterSelector, env.StringProvider, TestCustomProperties.CreateManager());

		// ソート条件を移動
		env.SearchDefinitions.MoveSortCondition(2, 0);
		sortVm.SortConditions.Select(x => x.Model).ShouldBe([sort3, sort1, sort2]);
		sortVm.CurrentCondition.Value.ShouldNotBeNull();
		sortVm.CurrentCondition.Value.Model.ShouldBeSameAs(sort2);

		// フィルター条件を移動
		env.SearchDefinitions.MoveFilteringCondition(0, 2);
		filterVm.FilteringConditions.Select(x => x.Model.FilterObject).ShouldBe([filter2, filter3, filter1]);
		filterVm.FilteringConditions.Where(x => x.IsSelected.Value).Select(x => x.Model.FilterObject).ShouldBe([filter3, filter1]);
	}

	/// <summary>
	/// フィルターの行を押すと、その行の適用だけが切り替わり、タブの状態と検索に 1 回ずつ反映されることを検証します。
	/// </summary>
	[Fact]
	public void FilterRow_Toggle_ChangesOnlyThatFilter() {
		using var env = new TestEnvironment();
		var filters = env.AddFilters("Filter 1", "Filter 2", "Filter 3");
		var dispatcher = new SearchConditionNotificationDispatcher();
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, dispatcher);
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());
		var rows = (IList<FilteringConditionViewModel>)vm.FilteringConditions;
		var searchCount = 0;
		using var subscription = dispatcher.FilterChanged.Subscribe(_ => searchCount++);

		rows[2].ToggleCommand.Execute(Unit.Default);
		rows.Select(x => x.IsSelected.Value).ShouldBe([false, false, true]);
		searchCount.ShouldBe(1);

		rows[0].ToggleCommand.Execute(Unit.Default);
		rows.Select(x => x.IsSelected.Value).ShouldBe([true, false, true]);
		env.TabState.SearchState.CurrentFilteringConditions.Value.ShouldBe([filters[0].Id, filters[2].Id], ignoreOrder: true);
		searchCount.ShouldBe(2);

		rows[2].ToggleCommand.Execute(Unit.Default);
		rows.Select(x => x.IsSelected.Value).ShouldBe([true, false, false]);
		env.TabState.SearchState.CurrentFilteringConditions.Value.ShouldBe([filters[0].Id]);
		searchCount.ShouldBe(3);
	}

	/// <summary>
	/// 何も適用していないときに全解除しても、検索し直さないことを検証します。
	/// </summary>
	[Fact]
	public void ClearSelection_WithoutSelectedFilters_DoesNotSearchAgain() {
		using var env = new TestEnvironment();
		env.AddFilters("Filter 1");
		var dispatcher = new SearchConditionNotificationDispatcher();
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, dispatcher);
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());
		var rows = (IList<FilteringConditionViewModel>)vm.FilteringConditions;
		rows[0].ToggleCommand.Execute(Unit.Default);
		var searchCount = 0;
		using var subscription = dispatcher.FilterChanged.Subscribe(_ => searchCount++);

		vm.ClearSelectionCommand.Execute(Unit.Default);
		vm.ClearSelectionCommand.Execute(Unit.Default);

		searchCount.ShouldBe(1);
	}

	/// <summary>
	/// 適用中のフィルターが 1 件のときだけその名前を出し、2 件以上のときは件数を読み上げることを検証します。
	/// </summary>
	[Fact]
	public void FilterSelectorViewModel_ShowsNameOnlyForSingleSelection() {
		using var env = new TestEnvironment();
		var filters = env.AddFilters("Favorites", string.Empty);
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, new SearchConditionNotificationDispatcher());
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());
		var rows = (IList<FilteringConditionViewModel>)vm.FilteringConditions;
		vm.SelectedConditionName.Value.ShouldBeEmpty();
		vm.SelectionStatusText.Value.ShouldBeEmpty();
		vm.HasMultipleSelectedConditions.Value.ShouldBeFalse();

		rows[0].ToggleCommand.Execute(Unit.Default);
		vm.SelectedConditionName.Value.ShouldBe("Favorites");
		vm.SelectionStatusText.Value.ShouldBe("Favorites");
		vm.HasMultipleSelectedConditions.Value.ShouldBeFalse();

		// 名前の変更に追従すること
		filters[0].DisplayName.Value = "Best";
		vm.SelectedConditionName.Value.ShouldBe("Best");
		vm.SelectionStatusText.Value.ShouldBe("Best");

		rows[1].ToggleCommand.Execute(Unit.Default);
		vm.SelectedConditionName.Value.ShouldBeEmpty();
		vm.SelectionStatusText.Value.ShouldBe("Details_Summary_SelectedCountFormat:2");
		vm.HasMultipleSelectedConditions.Value.ShouldBeTrue();

		// 名前のないフィルターは、一覧と同じ文言になること
		rows[0].ToggleCommand.Execute(Unit.Default);
		vm.SelectedConditionName.Value.ShouldBe("FilterManager_Untitled");
		vm.HasMultipleSelectedConditions.Value.ShouldBeFalse();
	}

	/// <summary>
	/// ツールチップが、適用中のフィルターの名前とルールを一覧の順番で並べ、ルールの変更と並び替えに追従することを検証します。
	/// </summary>
	[Fact]
	public void SelectionToolTip_ListsSelectedFiltersAndFollowsChanges() {
		using var env = new TestEnvironment();
		var filters = env.AddFilters("Favorites", "Photos", "Others");
		filters[0].FilterItemObjects.Add(new RateFilterItemObject { Rate = 4, SearchType = SearchTypeComparison.GreaterThanOrEqual });
		filters[1].FilterItemObjects.Add(new MediaTypeFilterItemObject { MediaType = MediaType.Image });
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, new SearchConditionNotificationDispatcher());
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());
		var rows = (IList<FilteringConditionViewModel>)vm.FilteringConditions;
		vm.SelectionToolTip.Value.ShouldBe("Filter_CompactButton.ToolTipService.ToolTip");

		rows[1].ToggleCommand.Execute(Unit.Default);
		rows[0].ToggleCommand.Execute(Unit.Default);
		ToLines(vm).ShouldBe(["Favorites", "• FilterItem_Rate_GreaterThanOrEqual:4", "Photos", "• FilterItem_MediaType_Image"]);

		filters[1].FilterItemObjects.Add(new ExistsFilterItemObject { Exists = true });
		ToLines(vm).ShouldBe(["Favorites", "• FilterItem_Rate_GreaterThanOrEqual:4", "Photos", "• FilterItem_MediaType_Image", "• FilterItem_Exists_True"]);

		env.SearchDefinitions.MoveFilteringCondition(1, 0);
		ToLines(vm).ShouldBe(["Photos", "• FilterItem_MediaType_Image", "• FilterItem_Exists_True", "Favorites", "• FilterItem_Rate_GreaterThanOrEqual:4"]);

		vm.ClearSelectionCommand.Execute(Unit.Default);
		vm.SelectionToolTip.Value.ShouldBe("Filter_CompactButton.ToolTipService.ToolTip");

		static string[] ToLines(FilterSelectorViewModel vm) {
			return vm.SelectionToolTip.Value.Split(Environment.NewLine);
		}
	}

	/// <summary>
	/// フィルター定義を追加・削除・全削除しても、残っているフィルターの適用状態と件数・名前が合っていることを検証します。
	/// </summary>
	[Fact]
	public void FilterSelectorViewModel_FollowsAddedAndRemovedDefinitions() {
		using var env = new TestEnvironment();
		var filters = env.AddFilters("Filter 1", "Filter 2");
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, new SearchConditionNotificationDispatcher());
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());
		var rows = (IList<FilteringConditionViewModel>)vm.FilteringConditions;
		rows[0].ToggleCommand.Execute(Unit.Default);
		rows[1].ToggleCommand.Execute(Unit.Default);

		// あとから足した行は適用されておらず、押すと適用されること
		env.AddFilters("Filter 3");
		rows.Select(x => x.IsSelected.Value).ShouldBe([true, true, false]);
		rows[2].ToggleCommand.Execute(Unit.Default);
		vm.SelectedCount.Value.ShouldBe(3);

		// 適用中の行を削除すると、残りだけが適用されたままになること
		env.SearchDefinitions.RemoveFilteringCondition(filters[0]);
		rows.Select(x => x.IsSelected.Value).ShouldBe([true, true]);
		vm.SelectedCount.Value.ShouldBe(2);
		env.SearchDefinitions.RemoveFilteringCondition(filters[1]);
		vm.SelectedConditionName.Value.ShouldBe("Filter 3");
		vm.SelectionToolTip.Value.ShouldStartWith("Filter 3");

		env.SearchDefinitions.FilteringConditions.Clear();
		vm.IsEmpty.Value.ShouldBeTrue();
		vm.SelectedCount.Value.ShouldBe(0);
		vm.HasSelectedConditions.Value.ShouldBeFalse();
		vm.SelectedConditionName.Value.ShouldBeEmpty();
		vm.SelectionToolTip.Value.ShouldBe("Filter_CompactButton.ToolTipService.ToolTip");
		env.TabState.SearchState.CurrentFilteringConditions.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 一覧への変更の通知があとから届く画面でも、定義の一覧が作り直されたときに、適用中の印と名前が残ることを検証します。
	/// </summary>
	[Fact]
	public void FilterSelectorViewModel_KeepsSelectionWhenDefinitionsAreReset() {
		var uiContext = new QueuedSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(uiContext);
		using var env = new TestEnvironment();
		env.AddFilters("Filter 1", "Filter 2");
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, new SearchConditionNotificationDispatcher());
		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());
		vm.FilteringConditions.First().ToggleCommand.Execute(Unit.Default);

		env.SearchDefinitions.FilteringConditions.Reverse();

		vm.SelectedCount.Value.ShouldBe(1);
		vm.SelectedConditionName.Value.ShouldBe("Filter 1");
		vm.SelectionToolTip.Value.ShouldStartWith("Filter 1");
		uiContext.RunAll();
		vm.FilteringConditions.Select(x => (x.DisplayName.Value, x.IsSelected.Value)).ShouldBe([("Filter 2", false), ("Filter 1", true)]);
	}

	/// <summary>
	/// 保存した状態からタブを開き直すと、適用中だったフィルターが最初から適用された状態で並び、検索し直さないことを検証します。
	/// </summary>
	[Fact]
	public void FilterSelectorViewModel_RestoresSelectionFromTabState() {
		using var env = new TestEnvironment();
		var filters = env.AddFilters("Filter 1", "Filter 2");
		env.TabState.SearchState.CurrentFilteringConditions.Value = [filters[1].Id];
		var dispatcher = new SearchConditionNotificationDispatcher();
		using var selector = new FilterSelector(env.TabState, env.SearchDefinitions, dispatcher);
		var searchCount = 0;
		using var subscription = dispatcher.FilterChanged.Subscribe(_ => searchCount++);

		using var vm = new FilterSelectorViewModel(selector, env.StringProvider, TestCustomProperties.CreateManager());

		vm.FilteringConditions.Select(x => x.IsSelected.Value).ShouldBe([false, true]);
		vm.SelectedCount.Value.ShouldBe(1);
		vm.SelectedConditionName.Value.ShouldBe("Filter 2");
		env.TabState.SearchState.CurrentFilteringConditions.Value.ShouldBe([filters[1].Id]);
		searchCount.ShouldBe(0);
	}

	private sealed class TestEnvironment : IDisposable {
		private readonly ServiceProvider _serviceProvider;

		public TestEnvironment() {
			var services = new ServiceCollection();
			services.AddTransient<SortObject>(sp => new SortObject(sp));
			services.AddTransient<SortItemObject>();
			services.AddTransient<FilterObject>();
			services.AddTransient<ExtensionObjectModel>();
			services.AddSingleton<SearchStateModel>();
			services.AddSingleton<ViewerStateModel>();
			services.AddTransient<ListViewerColumnStateModel>();
			services.AddSingleton<TabStateModel>();
			services.AddSingleton<IStringProvider, FormatAwareStubStringProvider>();

			this._serviceProvider = services.BuildServiceProvider();
			this.StringProvider = this._serviceProvider.GetRequiredService<IStringProvider>();
			this.SearchDefinitions = new SearchDefinitionsConfigModel(this._serviceProvider, this.StringProvider);
			this.TabState = this._serviceProvider.GetRequiredService<TabStateModel>();
		}

		public SearchDefinitionsConfigModel SearchDefinitions {
			get;
		}

		public TabStateModel TabState {
			get;
		}

		public IStringProvider StringProvider {
			get;
		}

		/// <summary>
		/// 指定した名前のフィルター定義を、順に追加します。
		/// </summary>
		/// <param name="names">追加するフィルターの名前。</param>
		/// <returns>追加したフィルター定義。</returns>
		public FilterObject[] AddFilters(params string[] names) {
			return [.. names.Select(name => {
				var filter = this.SearchDefinitions.AddFilteringCondition();
				filter.DisplayName.Value = name;
				return filter;
			})];
		}

		public void Dispose() {
			this._serviceProvider.Dispose();
		}
	}

	private sealed class FormatAwareStubStringProvider : IStringProvider {
		public string GetString(string key) {
			return key;
		}

		public string GetString(string key, params object?[] args) {
			return args.Length == 0 ? key : $"{key}:{string.Join(",", args)}";
		}

		public string GetPluralString(string baseKey, long count, params object?[] args) {
			var effectiveArgs = args is { Length: > 0 } ? args : [count];
			return $"{baseKey}:{string.Join(",", effectiveArgs)}";
		}
	}

	/// <summary>
	/// 画面のスレッドと同じように、渡された処理をためておき、あとから順に実行する同期コンテキスト。
	/// </summary>
	private sealed class QueuedSynchronizationContext : SynchronizationContext {
		private readonly Queue<Action> _actions = new();

		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			this._actions.Enqueue(() => d(state));
		}

		/// <summary>
		/// ためておいた処理をすべて実行します。
		/// </summary>
		public void RunAll() {
			while (this._actions.TryDequeue(out var action)) {
				action();
			}
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}