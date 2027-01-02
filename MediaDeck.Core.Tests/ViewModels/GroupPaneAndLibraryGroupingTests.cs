using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using MediaDeck.Common.Base;
using MediaDeck.Common.Collections;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Logging;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.ViewModels.Panes.GroupPanes;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Panes.StatusPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="GroupSelectorViewModel"/>、<see cref="MediaContentLibraryViewModel"/> のグルーピング表示、
/// および <see cref="ResetOnRangeNotifyCollectionChangedList{T}"/> の単体・結合テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class GroupPaneAndLibraryGroupingTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	public GroupPaneAndLibraryGroupingTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	[Fact]
	public void ResetOnRangeNotifyCollectionChangedList_TranslatesSingleAndRangeOperationsCorrectly() {
		var source = new ObservableList<int>();
		using var view = source.ToNotifyCollectionChangedResetOnRange();
		var events = new List<NotifyCollectionChangedAction>();
		view.CollectionChanged += (_, e) => events.Add(e.Action);

		// 単一 Add -> Add
		source.Add(1);
		view.ShouldBe([1]);
		events.ShouldBe([NotifyCollectionChangedAction.Add]);

		// 複数 AddRange -> 単一 Reset
		events.Clear();
		source.AddRange([2, 3, 4]);
		view.ShouldBe([1, 2, 3, 4]);
		events.ShouldBe([NotifyCollectionChangedAction.Reset]);

		// 空 AddRange -> 通知なし
		events.Clear();
		source.AddRange([]);
		events.ShouldBeEmpty();

		// 単一 Remove -> Remove
		events.Clear();
		source.Remove(2);
		view.ShouldBe([1, 3, 4]);
		events.ShouldBe([NotifyCollectionChangedAction.Remove]);

		// 複数 RemoveRange -> 単一 Reset
		events.Clear();
		source.RemoveRange(0, 2);
		view.ShouldBe([4]);
		events.ShouldBe([NotifyCollectionChangedAction.Reset]);

		// Clear -> Reset
		events.Clear();
		source.Clear();
		view.ShouldBeEmpty();
		events.ShouldBe([NotifyCollectionChangedAction.Reset]);

		// Dispose 後は通知しない
		events.Clear();
		view.Dispose();
		source.Add(99);
		events.ShouldBeEmpty();
	}

	/// <summary>
	/// 表示中のグループに続きを読み込んだとき、表示中のカードが作り直されないよう、Reset ではなく末尾への Add だけが通知されることを検証します。
	/// </summary>
	[Fact]
	public void MediaContentLibraryViewModel_Grouping_BatchAppendRaisesOnlyAddsOnGroupItems() {
		using var env = new TestEnvironment();
		env.SearchConfig.InitialLoadCount.Value = 2;
		env.SearchConfig.IncrementalLoadCount.Value = 3;

		env.SeedMediaItems([
			(1, @"C:\SameFolder\a1.jpg", @"C:\SameFolder"),
			(2, @"C:\SameFolder\a2.jpg", @"C:\SameFolder"),
			(3, @"C:\SameFolder\a3.jpg", @"C:\SameFolder"),
			(4, @"C:\SameFolder\a4.jpg", @"C:\SameFolder"),
			(5, @"C:\SameFolder\a5.jpg", @"C:\SameFolder"),
		]);

		var itemEvents = new List<(NotifyCollectionChangedAction Action, int Index)>();
		env.LibraryVm.GroupedFiles.CollectionChanged += (_, e) => {
			if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems is { Count: > 0 }) {
				foreach (MediaItemGroupViewModel group in e.NewItems) {
					group.Items.CollectionChanged += (_, args) => itemEvents.Add((args.Action, args.NewStartingIndex));
				}
			}
		};

		env.GroupSelector.CurrentGroupKey.Value = GroupKey.Folder;
		env.GroupSelector.Direction.Value = ListSortDirection.Ascending;
		env.LibraryVm.Reload();

		env.WaitUntil(() =>
			env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.Files.Count == 5
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		env.LibraryVm.GroupedFiles.Count.ShouldBe(1);
		env.LibraryVm.GroupedFiles[0].ItemCount.Value.ShouldBe(5);
		// 1 チャンク目 (2件) はグループ生成時に追加済みのため、2 チャンク目 (3件) の追記だけが 1 件ずつ通知される
		itemEvents.ShouldBe([
			(NotifyCollectionChangedAction.Add, 2),
			(NotifyCollectionChangedAction.Add, 3),
			(NotifyCollectionChangedAction.Add, 4),
		]);
	}

	[Fact]
	public void GroupSelectorViewModel_SyncsWithModelAndUpdatesStateProperties() {
		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(MediaDeck.Composition.Stores.State.Model.Objects.SortObject)))
			.Returns(() => new MediaDeck.Composition.Stores.State.Model.Objects.SortObject(spMock.Object));
		var searchDefinitions = new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
		var tabState = new TabStateModel(spMock.Object, new SearchStateModel(), new ViewerStateModel());
		using var dispatcher = new SearchConditionNotificationDispatcher();
		using var model = new GroupSelector(tabState, searchDefinitions, dispatcher);
		using var vm = new GroupSelectorViewModel(model, new StubStringProvider());

		var groupOptions = (IList<GroupOptionViewModel>)vm.GroupOptions;
		groupOptions.Count.ShouldBe(GroupKeyHelper.AllKeys.Count);
		vm.CurrentOption.Value.Key.ShouldBe(GroupKey.None);
		vm.IsGroupingEnabled.Value.ShouldBeFalse();
		vm.DirectionDisplayName.Value.ShouldBe("Sort_Direction_Descending");

		var folderOption = groupOptions.First(x => x.Key == GroupKey.Folder);
		vm.CurrentOption.Value = folderOption;
		vm.IsGroupingEnabled.Value.ShouldBeTrue();
		model.CurrentGroupKey.Value.ShouldBe(GroupKey.Folder);

		vm.Direction.Value = ListSortDirection.Ascending;
		vm.DirectionDisplayName.Value.ShouldBe("Sort_Direction_Ascending");
		model.Direction.Value.ShouldBe(ListSortDirection.Ascending);

		// SearchDefinitions 側で並び順変更・リセットすると GroupOptions に反映され、CurrentOption が維持されること
		var expectedFolderIndexBefore = groupOptions.IndexOf(folderOption);
		expectedFolderIndexBefore.ShouldBeGreaterThan(0);

		searchDefinitions.MoveGroupKey(expectedFolderIndexBefore, 1);
		groupOptions[1].Key.ShouldBe(GroupKey.Folder);
		vm.CurrentOption.Value.ShouldBeSameAs(folderOption);
		model.CurrentGroupKey.Value.ShouldBe(GroupKey.Folder);

		searchDefinitions.ResetGroupKeyOrder();
		groupOptions.Select(x => x.Key).ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);
		vm.CurrentOption.Value.ShouldBeSameAs(folderOption);
		model.CurrentGroupKey.Value.ShouldBe(GroupKey.Folder);
	}

	[Fact]
	public void MediaContentLibraryViewModel_Grouping_BuildsIncrementalGroupsAndDisposesOldGroupsOnResearch() {
		using var env = new TestEnvironment();
		env.SeedMediaItems([
			(1, @"C:\FolderB\b1.jpg", @"C:\FolderB"),
			(2, @"C:\FolderA\a1.jpg", @"C:\FolderA"),
			(3, @"C:\FolderA\a2.jpg", @"C:\FolderA"),
			(4, @"C:\FolderB\b2.jpg", @"C:\FolderB"),
			(5, @"C:\FolderC\c1.jpg", @"C:\FolderC"),
		]);

		// 1. グルーピング OFF 時
		env.GroupSelector.CurrentGroupKey.Value = GroupKey.None;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 5
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		env.LibraryVm.IsGrouped.Value.ShouldBeFalse();
		env.LibraryVm.GroupedFiles.ShouldBeEmpty();

		// 2. フォルダでグルーピング ON（昇順：FolderA(2) -> FolderB(2) -> FolderC(1)、バッチ2件ずつ跨ぐ）
		env.GroupSelector.CurrentGroupKey.Value = GroupKey.Folder;
		env.GroupSelector.Direction.Value = ListSortDirection.Ascending;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.Files.Count == 5
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		env.LibraryVm.GroupedFiles.Count.ShouldBe(3);
		env.LibraryVm.GroupedFiles[0].Title.ShouldBe(@"C:\FolderA");
		env.LibraryVm.GroupedFiles[0].ItemCount.Value.ShouldBe(2);
		env.LibraryVm.GroupedFiles[0].ItemCountNumberText.Value.ShouldBe("2");
		env.LibraryVm.GroupedFiles[0].IsExpanded.Value.ShouldBeTrue();
		env.LibraryVm.GroupedFiles[1].Title.ShouldBe(@"C:\FolderB");
		env.LibraryVm.GroupedFiles[1].ItemCount.Value.ShouldBe(2);
		env.LibraryVm.GroupedFiles[2].Title.ShouldBe(@"C:\FolderC");
		env.LibraryVm.GroupedFiles[2].ItemCount.Value.ShouldBe(1);

		var oldGroups = env.LibraryVm.GroupedFiles.ToArray();

		// 3. 再検索（降順へ切り替え）：旧グループが破棄され、FolderC -> FolderB -> FolderA に組み直される
		env.GroupSelector.Direction.Value = ListSortDirection.Descending;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 5
			&& env.LibraryVm.GroupedFiles.Count == 3
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& env.LibraryVm.GroupedFiles.FirstOrDefault()?.Title == @"C:\FolderC");

		foreach (var oldGroup in oldGroups) {
			oldGroup.DisposeState.ShouldBe(DisposeState.Disposed);
		}
		env.LibraryVm.GroupedFiles.Select(g => g.Title).ShouldBe([@"C:\FolderC", @"C:\FolderB", @"C:\FolderA"]);

		// 4. グルーピング OFF へ戻す
		var activeGroups = env.LibraryVm.GroupedFiles.ToArray();
		env.GroupSelector.CurrentGroupKey.Value = GroupKey.None;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			!env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.Files.Count == 5
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		env.LibraryVm.GroupedFiles.ShouldBeEmpty();
		foreach (var g in activeGroups) {
			g.DisposeState.ShouldBe(DisposeState.Disposed);
		}
	}

	[Fact]
	public void MediaContentLibraryViewModel_LoadMore_UpdatesLoadedCountAndGroupsInBatches() {
		using var env = new TestEnvironment();
		env.SearchConfig.MaxLoadCount.Value = 3;
		env.SearchConfig.InitialLoadCount.Value = 2;
		env.SearchConfig.IncrementalLoadCount.Value = 2;

		env.SeedMediaItems([
			(1, @"C:\FolderA\a1.jpg", @"C:\FolderA"),
			(2, @"C:\FolderA\a2.jpg", @"C:\FolderA"),
			(3, @"C:\FolderB\b1.jpg", @"C:\FolderB"),
			(4, @"C:\FolderB\b2.jpg", @"C:\FolderB"),
			(5, @"C:\FolderC\c1.jpg", @"C:\FolderC"),
			(6, @"C:\FolderC\c2.jpg", @"C:\FolderC"),
			(7, @"C:\FolderD\d1.jpg", @"C:\FolderD"),
		]);

		env.GroupSelector.CurrentGroupKey.Value = GroupKey.Folder;
		env.GroupSelector.Direction.Value = ListSortDirection.Ascending;

		// 初回ロード（MaxLoadCount = 3）
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 3
			&& env.LibraryVm.TotalCount.Value == 7
			&& env.LibraryVm.CanLoadMore.Value
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& ((ICommand)env.LibraryVm.LoadMoreCommand).CanExecute(null));

		env.LibraryVm.LoadedCount.Value.ShouldBe(3);
		env.LibraryVm.TotalCount.Value.ShouldBe(7);
		env.LibraryVm.CanLoadMore.Value.ShouldBeTrue();
		env.LibraryVm.GroupedFiles.Sum(g => g.ItemCount.Value).ShouldBe(3);

		// LoadedCount の PropertyChanged がアイテム単位ではなくバッチ単位で発火することを記録
		var loadedCountValues = new List<int>();
		var loadedCountSenders = new List<object?>();
		PropertyChangedEventHandler onLoadedCountChanged = (sender, e) => {
			if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(BindableReactiveProperty<int>.Value)) {
				loadedCountSenders.Add(sender);
				loadedCountValues.Add(env.LibraryVm.LoadedCount.Value);
			}
		};
		((INotifyPropertyChanged)env.LibraryVm.LoadedCount).PropertyChanged += onLoadedCountChanged;

		try {
			// 1回目の LoadMore（skip=3, maxLoadCount=3 -> 2件バッチ + 1件バッチで計6件へ）
			env.LibraryVm.LoadMoreCommand.Execute(Unit.Default);
			env.WaitUntil(() =>
				env.LibraryVm.Files.Count == 6
				&& env.LibraryVm.LoadedCount.Value == 6
				&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
				&& ((ICommand)env.LibraryVm.LoadMoreCommand).CanExecute(null));

			env.LibraryVm.TotalCount.Value.ShouldBe(7);
			env.LibraryVm.CanLoadMore.Value.ShouldBeTrue();
			env.LibraryVm.GroupedFiles.Sum(g => g.ItemCount.Value).ShouldBe(6);
			loadedCountSenders.ShouldNotBeEmpty();
			loadedCountSenders.All(s => ReferenceEquals(s, env.LibraryVm.LoadedCount)).ShouldBeTrue();
			loadedCountValues.ShouldBe([5, 6]);

			// 2回目の LoadMore（skip=6, maxLoadCount=3 -> 残り1件で計7件へ、CanLoadMore が false になる）
			loadedCountValues.Clear();
			env.LibraryVm.LoadMoreCommand.Execute(Unit.Default);
			env.WaitUntil(() =>
				env.LibraryVm.Files.Count == 7
				&& !env.LibraryVm.CanLoadMore.Value
				&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
				&& !env.LibraryVm.IsLoadingMore.Value);

			env.LibraryVm.LoadedCount.Value.ShouldBe(7);
			env.LibraryVm.TotalCount.Value.ShouldBe(7);
			env.LibraryVm.CanLoadMore.Value.ShouldBeFalse();
			env.LibraryVm.GroupedFiles.Sum(g => g.ItemCount.Value).ShouldBe(7);
			loadedCountValues.ShouldBe([7]);

			// グルーピング OFF へ切り替えて Reload すると、初期件数にリセット・再同期される
			loadedCountValues.Clear();
			env.GroupSelector.CurrentGroupKey.Value = GroupKey.None;
			env.LibraryVm.Reload();
			env.WaitUntil(() =>
				!env.LibraryVm.IsGrouped.Value
				&& env.LibraryVm.Files.Count == 3
				&& env.LibraryVm.CanLoadMore.Value
				&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

			env.LibraryVm.LoadedCount.Value.ShouldBe(3);
			env.LibraryVm.TotalCount.Value.ShouldBe(7);
			loadedCountValues.ShouldContain(0);
			loadedCountValues.Last().ShouldBe(3);
		} finally {
			((INotifyPropertyChanged)env.LibraryVm.LoadedCount).PropertyChanged -= onLoadedCountChanged;
		}
	}

	/// <summary>
	/// 評価の変更などでグループ分けに使う値が変わっても、アイテムは次の検索まで元のグループに留まり、
	/// 一覧から消えないことを検証します。検索をやり直すと新しい値のグループに入ります。
	/// </summary>
	[Fact]
	public void MediaContentLibraryViewModel_Grouping_KeepsItemInGroupUntilNextSearch() {
		using var env = new TestEnvironment();
		env.SeedMediaItems([
			(1, @"C:\FolderA\a1.jpg", @"C:\FolderA"),
			(2, @"C:\FolderA\a2.jpg", @"C:\FolderA"),
		]);

		env.GroupSelector.CurrentGroupKey.Value = GroupKey.Rate;
		env.GroupSelector.Direction.Value = ListSortDirection.Descending;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.Files.Count == 2
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& env.LibraryVm.GroupedFiles.Count == 1);

		var group = env.LibraryVm.GroupedFiles[0];
		var item = group.Items[0];
		env.WaitFor(env.GetService<MediaItemRateEditor>().SetRateAsync([item.FileModel], 3));

		// 評価は変わるが、アイテムは元のグループ（評価なし）に残り、一覧からも消えない
		item.FileModel.Rate.ShouldBe(3);
		env.LibraryVm.Files.Count.ShouldBe(2);
		env.LibraryVm.GroupedFiles.Count.ShouldBe(1);
		env.LibraryVm.GroupedFiles[0].ShouldBeSameAs(group);
		group.GroupId.ShouldBe("rate:0");
		group.Items.ShouldContain(item);
		group.ItemCount.Value.ShouldBe(2);
		env.LibraryVm.FindGroupForItem(item).ShouldBeSameAs(group);

		// 検索をやり直すと、新しい評価のグループに入る（降順のため評価 3 のグループが先）
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 2
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& env.LibraryVm.GroupedFiles.Count == 2);
		env.LibraryVm.GroupedFiles.Select(g => g.GroupId).ToArray().ShouldBe(["rate:3", "rate:0"]);
		env.LibraryVm.GroupedFiles[0].Items.Select(x => x.FileModel.Id).ToArray().ShouldBe([item.FileModel.Id]);
		env.LibraryVm.GroupedFiles[1].ItemCount.Value.ShouldBe(1);
	}

	[Fact]
	public void MediaContentLibraryViewModel_ActiveGroup_ResolvesItemsInO1AndTracksLoadMoreAndClear() {
		using var env = new TestEnvironment();
		env.SearchConfig.MaxLoadCount.Value = 4;
		env.SearchConfig.InitialLoadCount.Value = 2;
		env.SearchConfig.IncrementalLoadCount.Value = 2;

		env.SeedMediaItems([
			(1, @"C:\FolderA\a1.jpg", @"C:\FolderA"),
			(2, @"C:\FolderA\a2.jpg", @"C:\FolderA"),
			(3, @"C:\FolderB\b1.jpg", @"C:\FolderB"),
			(4, @"C:\FolderB\b2.jpg", @"C:\FolderB"),
			(5, @"C:\FolderC\c1.jpg", @"C:\FolderC"),
			(6, @"C:\FolderC\c2.jpg", @"C:\FolderC"),
		]);

		env.GroupSelector.CurrentGroupKey.Value = GroupKey.Folder;
		env.GroupSelector.Direction.Value = ListSortDirection.Ascending;

		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.Files.Count == 4
			&& env.LibraryVm.TotalCount.Value == 6
			&& env.LibraryVm.CanLoadMore.Value
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& ((ICommand)env.LibraryVm.LoadMoreCommand).CanExecute(null));

		// 初回ロード時は先頭グループが ActiveGroup に自動設定される
		var groupA = env.LibraryVm.GroupedFiles[0];
		var groupB = env.LibraryVm.GroupedFiles[1];
		env.LibraryVm.ActiveGroup.Value.ShouldBeSameAs(groupA);
		env.LibraryVm.FindGroupForItem(null).ShouldBeNull();
		env.LibraryVm.FindGroupForItem(groupB.Items[0]).ShouldBeSameAs(groupB);

		// 同一グループの別アイテムを渡しても ActiveGroup の変更通知が重複発火しないこと
		var activeGroupChangeCount = 0;
		((INotifyPropertyChanged)env.LibraryVm.ActiveGroup).PropertyChanged += (_, e) => {
			if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(BindableReactiveProperty<MediaItemGroupViewModel?>.Value)) {
				activeGroupChangeCount++;
			}
		};

		env.LibraryVm.UpdateActiveGroupForItem(groupA.Items[1]);
		activeGroupChangeCount.ShouldBe(0);
		env.LibraryVm.ActiveGroup.Value.ShouldBeSameAs(groupA);

		// 別グループのアイテムを渡すと ActiveGroup が切り替わること
		env.LibraryVm.UpdateActiveGroupForItem(groupB.Items[0]);
		activeGroupChangeCount.ShouldBe(1);
		env.LibraryVm.ActiveGroup.Value.ShouldBeSameAs(groupB);

		// 追加読み込みで新グループが増えても追跡できること
		env.LibraryVm.LoadMoreCommand.Execute(Unit.Default);
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 6
			&& env.LibraryVm.GroupedFiles.Count == 3
			&& !env.LibraryVm.CanLoadMore.Value
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& !env.LibraryVm.IsLoadingMore.Value);

		var groupC = env.LibraryVm.GroupedFiles[2];
		env.LibraryVm.UpdateActiveGroupForItem(groupC.Items[0]);
		env.LibraryVm.ActiveGroup.Value.ShouldBeSameAs(groupC);

		// グルーピング OFF 時は ActiveGroup と FindGroupForItem が null になり、破棄済みグループを参照しないこと
		env.GroupSelector.CurrentGroupKey.Value = GroupKey.None;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			!env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.Files.Count == 4
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		env.LibraryVm.ActiveGroup.Value.ShouldBeNull();
		groupA.DisposeState.ShouldBe(DisposeState.Disposed);
		groupB.DisposeState.ShouldBe(DisposeState.Disposed);
		groupC.DisposeState.ShouldBe(DisposeState.Disposed);
		env.LibraryVm.FindGroupForItem(env.LibraryVm.Files[0]).ShouldBeNull();
	}

	[Fact]
	public void ViewerPaneViewModels_GroupJumpPaneSettings_SyncBidirectionallyWithTabState() {
		using var env = new TestEnvironment();
		using var wrapVm = env.GetService<WrapViewerViewModel>();
		using var listVm = env.GetService<ListViewerViewModel>();

		// 初期値確認
		wrapVm.IsGroupJumpPaneOpen.Value.ShouldBeTrue();
		listVm.IsGroupJumpPaneOpen.Value.ShouldBeTrue();
		wrapVm.GroupJumpPaneWidth.Value.ShouldBe(200);
		listVm.GroupJumpPaneWidth.Value.ShouldBe(200);

		// コマンドでトグルすると TabState.ViewerState および他ビューアー VM にも同期される
		wrapVm.ToggleGroupJumpPaneCommand.Execute(Unit.Default);
		wrapVm.IsGroupJumpPaneOpen.Value.ShouldBeFalse();
		env.TabState.ViewerState.IsGroupJumpPaneOpen.Value.ShouldBeFalse();
		listVm.IsGroupJumpPaneOpen.Value.ShouldBeFalse();

		// 幅変更も双方向に同期される
		listVm.GroupJumpPaneWidth.Value = 265;
		env.TabState.ViewerState.GroupJumpPaneWidth.Value.ShouldBe(265);
		wrapVm.GroupJumpPaneWidth.Value.ShouldBe(265);
	}

	/// <summary>
	/// <see cref="MediaContentLibraryViewModel"/> の Load More 関連状態プロパティ
	/// （<c>IsLoadingMore</c> / <c>ShowLoadMore</c> / <c>RemainingCount</c> / <c>RemainingCountText</c> /
	/// <c>NextLoadCount</c> / <c>NextLoadCountText</c> / <c>LoadMoreSummaryText</c> / <c>LoadMoreToolTip</c>）が
	/// 初期状態・初回ロード後・設定変更時・追加読み込み後に正しく遷移することを検証します。
	/// </summary>
	[Fact]
	public void MediaContentLibraryViewModel_LoadMoreStateProperties_TrackProgressAndRemainingCount() {
		using var env = new TestEnvironment();
		env.SearchConfig.MaxLoadCount.Value = 3;
		env.SearchConfig.InitialLoadCount.Value = 2;
		env.SearchConfig.IncrementalLoadCount.Value = 2;

		// 初期状態
		env.LibraryVm.IsLoadingMore.Value.ShouldBeFalse();
		env.LibraryVm.ShowLoadMore.Value.ShouldBeFalse();
		env.LibraryVm.RemainingCount.Value.ShouldBe(0);
		env.LibraryVm.RemainingCountText.Value.ShouldBe(string.Empty);
		env.LibraryVm.NextLoadCount.Value.ShouldBe(0);
		env.LibraryVm.NextLoadCountText.Value.ShouldBe(string.Empty);
		env.LibraryVm.LoadMoreSummaryText.Value.ShouldBe(string.Empty);
		env.LibraryVm.LoadMoreToolTip.Value.ShouldBe("StatusBar_LoadMore.ToolTipService.ToolTip");

		var folderA = Path.Combine("media", "FolderA");
		var folderB = Path.Combine("media", "FolderB");
		var folderC = Path.Combine("media", "FolderC");
		var folderD = Path.Combine("media", "FolderD");
		env.SeedMediaItems([
			(1, Path.Combine(folderA, "a1.jpg"), folderA),
			(2, Path.Combine(folderA, "a2.jpg"), folderA),
			(3, Path.Combine(folderB, "b1.jpg"), folderB),
			(4, Path.Combine(folderB, "b2.jpg"), folderB),
			(5, Path.Combine(folderC, "c1.jpg"), folderC),
			(6, Path.Combine(folderC, "c2.jpg"), folderC),
			(7, Path.Combine(folderD, "d1.jpg"), folderD),
		]);

		// 初回ロード後（3/7件、MaxLoadCount = 3）
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 3
			&& env.LibraryVm.TotalCount.Value == 7
			&& env.LibraryVm.CanLoadMore.Value
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& ((ICommand)env.LibraryVm.LoadMoreCommand).CanExecute(null));

		env.LibraryVm.ShowLoadMore.Value.ShouldBeTrue();
		env.LibraryVm.IsLoadingMore.Value.ShouldBeFalse();
		env.LibraryVm.RemainingCount.Value.ShouldBe(4);
		env.LibraryVm.RemainingCountText.Value.ShouldNotBeNullOrEmpty();
		env.LibraryVm.NextLoadCount.Value.ShouldBe(3);
		env.LibraryVm.NextLoadCountText.Value.ShouldBe("+3");
		env.LibraryVm.LoadMoreSummaryText.Value.ShouldNotBeNullOrEmpty();
		env.LibraryVm.LoadMoreToolTip.Value.ShouldNotBeNullOrEmpty();
		env.LibraryVm.LoadMoreToolTip.Value.ShouldBe("Viewer_LoadMoreToolTipPartialFormat");

		// SearchConfig.MaxLoadCount の変更に追従することを確認し、元に戻す
		env.SearchConfig.MaxLoadCount.Value = 2;
		env.WaitUntil(() => env.LibraryVm.NextLoadCount.Value == 2);
		env.LibraryVm.NextLoadCountText.Value.ShouldBe("+2");
		env.SearchConfig.MaxLoadCount.Value = 3;
		env.WaitUntil(() => env.LibraryVm.NextLoadCount.Value == 3);
		env.LibraryVm.NextLoadCountText.Value.ShouldBe("+3");

		// 1回目の LoadMore 後（6/7件、MaxLoadCount = 3）
		env.LibraryVm.LoadMoreCommand.Execute(Unit.Default);
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 6
			&& env.LibraryVm.LoadedCount.Value == 6
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& !env.LibraryVm.IsLoadingMore.Value
			&& ((ICommand)env.LibraryVm.LoadMoreCommand).CanExecute(null));

		env.LibraryVm.RemainingCount.Value.ShouldBe(1);
		env.LibraryVm.RemainingCountText.Value.ShouldNotBeNullOrEmpty();
		env.LibraryVm.NextLoadCount.Value.ShouldBe(1);
		env.LibraryVm.NextLoadCountText.Value.ShouldBe("+1");
		env.LibraryVm.LoadMoreToolTip.Value.ShouldBe("Viewer_LoadMoreToolTipAllFormat");
		env.LibraryVm.ShowLoadMore.Value.ShouldBeTrue();
		env.LibraryVm.IsLoadingMore.Value.ShouldBeFalse();

		// 2回目の LoadMore 後（7/7件）
		// IsLoadingMore は LoadMoreAsync から戻った後に false へ戻るため、Files / CanLoadMore / SearchElapsedMilliseconds が
		// 揃った時点ではまだ読み込み中のことがある。ShowLoadMore は CanLoadMore と IsLoadingMore から導出されるので、
		// これが false になるまで待てば両方の入力が確定している。
		env.LibraryVm.LoadMoreCommand.Execute(Unit.Default);
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 7
			&& !env.LibraryVm.CanLoadMore.Value
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& !env.LibraryVm.ShowLoadMore.Value);

		env.LibraryVm.RemainingCount.Value.ShouldBe(0);
		env.LibraryVm.RemainingCountText.Value.ShouldBe(string.Empty);
		env.LibraryVm.NextLoadCount.Value.ShouldBe(0);
		env.LibraryVm.NextLoadCountText.Value.ShouldBe(string.Empty);
		env.LibraryVm.ShowLoadMore.Value.ShouldBeFalse();
		env.LibraryVm.IsLoadingMore.Value.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="ViewerSelectorViewModel.IsEmptyResult"/> が、検索前は <see langword="false"/>、
	/// 検索完了時に 0 件なら <see langword="true"/>、1 件以上なら <see langword="false"/> になることを検証します。
	/// </summary>
	[Fact]
	public void ViewerSelectorViewModel_IsEmptyResult_TrueOnlyWhenSearchCompletedWithNoResults() {
		using var env = new TestEnvironment();
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();

		// 検索前（総数が未確定）は空とみなさない
		viewerSelector.IsEmptyResult.Value.ShouldBeFalse();

		// 0 件で検索完了
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.TotalCount.Value == 0
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
		viewerSelector.IsEmptyResult.Value.ShouldBeTrue();

		// 1 件以上で検索完了
		var folderA = Path.Combine("media", "FolderA");
		env.SeedMediaItems([(1, Path.Combine(folderA, "a1.jpg"), folderA)]);
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.TotalCount.Value == 1
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
		viewerSelector.IsEmptyResult.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 比較している間は、比較画面で対象にした画像だけが詳細ペインに出て、比較を終えると元の選択に戻ることを検証します。
	/// あわせて、検索し直したときと、表示するビューアを切り替えたときに、比較が終わることを検証します。
	/// </summary>
	[Fact]
	public void ImageComparison_DrivesDetailPaneAndEndsWhenListChanges() {
		using var env = new TestEnvironment();
		var tab = env.GetService<TabContentViewModel>();
		var comparison = tab.ViewerSelectorViewModel.Comparison;
		var folder = Path.Combine("media", "FolderA");
		env.SeedMediaItems([
			(1, Path.Combine(folder, "a1.jpg"), folder),
			(2, Path.Combine(folder, "a2.jpg"), folder),
			(3, Path.Combine(folder, "a3.jpg"), folder),
		]);
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 3
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
		env.LibraryVm.SelectedFiles.Value = GetFiles();
		GetTargetIds().ShouldBe([1L, 2L, 3L]);

		// 選んだ順ではなく、一覧に並んでいる順に並べる
		tab.ViewerSelectorViewModel.WrapViewerViewModel.CompareFiles([.. GetFiles().Reverse()]);
		comparison.Items.Select(x => x.Item).ShouldBe(GetFiles());
		GetTargetIds().ShouldBe([1L]);
		comparison.MoveActive(1);
		GetTargetIds().ShouldBe([2L]);
		comparison.End();
		GetTargetIds().ShouldBe([1L, 2L, 3L]);

		comparison.Start(GetFiles());
		tab.ViewerSelectorViewModel.SelectedViewerPane.Value = tab.ViewerSelectorViewModel.ViewerPaneViewModels.Last();
		comparison.IsComparing.Value.ShouldBeFalse();

		comparison.Start(GetFiles());
		env.LibraryVm.Reload();
		// 比較は検索のスレッドで終わり、IsComparing が false になった時点では、まだ画像が並んでいることがある。
		// SearchElapsedMilliseconds は、比較が終わる前に null へ戻り、検索が終わると値が入る。
		// IsComparing の次に確かめれば、比較を終える処理が最後まで済んでいる。
		env.WaitUntil(() =>
			!comparison.IsComparing.Value
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
		comparison.Items.ShouldBeEmpty();

		IMediaItemViewModel[] GetFiles() {
			return env.LibraryVm.Files.Select(x => x).ToArray();
		}

		long[] GetTargetIds() {
			return tab.DetailSelectorViewModel.TargetFiles.Value.ShouldNotBeNull().Select(x => x.Id).ToArray();
		}
	}

	/// <summary>
	/// グループ一覧パネルを閉じているグルーピング表示のときだけ、ビューアー右上にジャンプボタンを出し、
	/// ジャンプ要求がそのビューアーにだけ届くことを検証します。あわせてフォルダーのグループの短い名前と親パスを検証します。
	/// </summary>
	[Fact]
	public void ViewerPaneViewModel_ShowGroupJumpButton_FollowsGroupingAndPaneState() {
		using var env = new TestEnvironment();
		using var wrapVm = env.GetService<WrapViewerViewModel>();
		using var listVm = env.GetService<ListViewerViewModel>();
		env.SeedMediaItems([
			(1, @"C:\Photos\FolderA\a1.jpg", @"C:\Photos\FolderA"),
			(2, @"C:\Photos\FolderB\b1.jpg", @"C:\Photos\FolderB"),
		]);

		// グルーピングしていないときは出さない
		env.TabState.ViewerState.IsGroupJumpPaneOpen.Value = false;
		wrapVm.ShowGroupJumpButton.Value.ShouldBeFalse();
		env.LibraryVm.GroupKeyDisplayName.Value.ShouldBeEmpty();

		env.GroupSelector.CurrentGroupKey.Value = GroupKey.Folder;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.IsGrouped.Value
			&& env.LibraryVm.GroupedFiles.Count == 2
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		env.LibraryVm.GroupKeyDisplayName.Value.ShouldBe("GroupKey_Folder");
		// グループの並び順は既定の向きに依存するため、タイトルで探す
		var groupB = env.LibraryVm.GroupedFiles.Single(g => g.Title.EndsWith("FolderB", StringComparison.Ordinal));
		groupB.ShortTitle.ShouldBe("FolderB");
		groupB.Context.ShouldBe(@"C:\Photos");
		groupB.HasContext.ShouldBeTrue();
		groupB.ItemCountNumberText.Value.ShouldBe("1");

		// パネルを閉じている間だけ出す
		wrapVm.ShowGroupJumpButton.Value.ShouldBeTrue();
		listVm.ShowGroupJumpButton.Value.ShouldBeTrue();
		wrapVm.ToggleGroupJumpPaneCommand.Execute(Unit.Default);
		wrapVm.ShowGroupJumpButton.Value.ShouldBeFalse();
		listVm.ShowGroupJumpButton.Value.ShouldBeFalse();

		// 幅が足りずにパネルを隠しているビューアーでは、開く設定のままでも出す
		wrapVm.IsGroupJumpPaneHiddenByWidth.Value = true;
		wrapVm.ShowGroupJumpButton.Value.ShouldBeTrue();
		listVm.ShowGroupJumpButton.Value.ShouldBeFalse();
		wrapVm.IsGroupJumpPaneOpen.Value.ShouldBeTrue();
		wrapVm.IsGroupJumpPaneHiddenByWidth.Value = false;
		wrapVm.ShowGroupJumpButton.Value.ShouldBeFalse();

		// ジャンプ要求は要求したビューアーにだけ届く
		MediaItemGroupViewModel? wrapRequested = null;
		MediaItemGroupViewModel? listRequested = null;
		using var wrapSubscription = wrapVm.GroupJumpRequested.Subscribe(g => wrapRequested = g);
		using var listSubscription = listVm.GroupJumpRequested.Subscribe(g => listRequested = g);
		listVm.RequestGroupJump(groupB);
		listRequested.ShouldBeSameAs(groupB);
		wrapRequested.ShouldBeNull();
	}

	/// <summary>
	/// <see cref="ViewerSelectorViewModel"/> が、空状態からフィルターを解除できるよう
	/// 同じタブスコープの <see cref="FilterSelectorViewModel"/> を公開していることを検証します。
	/// </summary>
	[Fact]
	public void ViewerSelectorViewModel_ExposesFilterSelectorOfSameTabScope() {
		using var env = new TestEnvironment();

		var viewerSelector = env.GetService<ViewerSelectorViewModel>();

		viewerSelector.FilterSelectorViewModel.ShouldBeSameAs(env.GetService<FilterSelectorViewModel>());
		viewerSelector.MediaContentLibraryViewModel.ShouldBeSameAs(env.LibraryVm);
	}

	/// <summary>
	/// 何も選択せずに詳細ビューアへ切り替えると、先頭のファイルが選択されることを検証します。
	/// グルーピング中は、先頭のグループの先頭のファイルになります。
	/// </summary>
	/// <param name="groupKey">グルーピングの条件。</param>
	[Theory]
	[InlineData(GroupKey.None)]
	[InlineData(GroupKey.Folder)]
	public void OpenDetailViewer_WithoutSelection_SelectsFirstFile(GroupKey groupKey) {
		using var env = new TestEnvironment();
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		LoadThreeFiles(env, groupKey);
		env.LibraryVm.SelectedFile.Value.ShouldBeNull();

		viewerSelector.SelectedViewerPane.Value = viewerSelector.DetailViewerViewModel;

		var first = groupKey == GroupKey.None ? env.LibraryVm.Files[0] : env.LibraryVm.GroupedFiles[0].Items[0];
		env.LibraryVm.SelectedFile.Value.ShouldBeSameAs(first);
		env.LibraryVm.SelectedFiles.Value.ShouldBe([first]);
		viewerSelector.DetailViewerViewModel.SelectedFile.Value.ShouldBeSameAs(first);
	}

	/// <summary>
	/// すでに選択しているファイルがあれば、詳細ビューアへ切り替えても選択が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void OpenDetailViewer_WithSelection_KeepsSelection() {
		using var env = new TestEnvironment();
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		LoadThreeFiles(env);
		var second = env.LibraryVm.Files[1];
		var third = env.LibraryVm.Files[2];
		env.LibraryVm.SelectedFiles.Value = [second, third];
		env.LibraryVm.SelectedFile.Value = second;

		viewerSelector.SelectedViewerPane.Value = viewerSelector.DetailViewerViewModel;

		env.LibraryVm.SelectedFile.Value.ShouldBeSameAs(second);
		env.LibraryVm.SelectedFiles.Value.ShouldBe([second, third]);
	}

	/// <summary>
	/// 地図のピンのように <see cref="MediaContentLibraryViewModel.SelectedFiles"/> だけで選択しているときは、
	/// 一覧の先頭ではなく、選択しているファイルが詳細ビューアに表示されることを検証します。
	/// </summary>
	[Fact]
	public void OpenDetailViewer_WithOnlySelectedFiles_SelectsFromThem() {
		using var env = new TestEnvironment();
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		LoadThreeFiles(env);
		var third = env.LibraryVm.Files[2];
		env.LibraryVm.SelectedFiles.Value = [third];

		viewerSelector.SelectedViewerPane.Value = viewerSelector.DetailViewerViewModel;

		env.LibraryVm.SelectedFile.Value.ShouldBeSameAs(third);
		env.LibraryVm.SelectedFiles.Value.ShouldBe([third]);
	}

	/// <summary>
	/// 詳細ビューアで開いたタブでは、最初のファイルが読み込まれたときに先頭のファイルが選択されることを検証します。
	/// 選択するのは開いたときだけで、開いたまま検索し直したときは未選択のままになります。
	/// </summary>
	[Fact]
	public void OpenDetailViewer_BeforeFilesAreLoaded_SelectsFirstFileOnce() {
		using var env = new TestEnvironment();
		env.TabState.ViewerState.ActiveViewer.Value = ViewerType.Detail;
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		viewerSelector.SelectedViewerPane.Value.ShouldBeSameAs(viewerSelector.DetailViewerViewModel);

		LoadThreeFiles(env);

		env.LibraryVm.SelectedFile.Value.ShouldBeSameAs(env.LibraryVm.Files[0]);
		env.LibraryVm.SelectedFiles.Value.ShouldBe([env.LibraryVm.Files[0]]);

		env.LibraryVm.Reload();
		env.WaitUntil(() => env.LibraryVm.SelectedFile.Value is null);
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 3
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
		env.LibraryVm.SelectedFile.Value.ShouldBeNull();
	}

	/// <summary>
	/// ファイルが読み込まれる前に詳細ビューアから離れたら、先頭のファイルを選択しないことを検証します。
	/// </summary>
	[Fact]
	public void LeaveDetailViewer_BeforeFilesAreLoaded_DoesNotSelectFirstFile() {
		using var env = new TestEnvironment();
		env.TabState.ViewerState.ActiveViewer.Value = ViewerType.Detail;
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		viewerSelector.SelectedViewerPane.Value = viewerSelector.WrapViewerViewModel;

		LoadThreeFiles(env);

		env.LibraryVm.SelectedFile.Value.ShouldBeNull();
		env.LibraryVm.SelectedFiles.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 「戻る」で選択を復元する途中に詳細ビューアを開いたときは、復元するファイルが選択されることを検証します。
	/// 復元するファイルが検索結果になければ、先頭のファイルが選択されます。
	/// </summary>
	/// <param name="isTargetRemoved">復元するファイルが登録から削除されているかどうか。</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void OpenDetailViewer_WhileRestoringSelection_PrefersRestoredFile(bool isTargetRemoved) {
		using var env = new TestEnvironment();
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		LoadThreeFiles(env);
		var firstId = env.LibraryVm.Files[0].FileModel.Id;
		var targetId = env.LibraryVm.Files[1].FileModel.Id;
		env.LibraryVm.SelectedFile.Value = env.LibraryVm.Files[1];

		// 別の検索に移って選択を外し、必要なら復元するファイルを削除してから戻る
		env.GetService<SearchConditionManagerViewModel>().AddWordCondition("file1");
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 1
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
		env.LibraryVm.SelectedFile.Value.ShouldBeNull();
		if (isTargetRemoved) {
			using var db = env.GetService<IDbContextFactory<MediaDeckDbContext>>().CreateDbContext();
			db.MediaItems.Where(x => x.MediaItemId == targetId).ExecuteDelete();
		}
		var selectedIds = new List<long>();
		using var subscription = env.LibraryVm.SelectedFile.Subscribe(x => {
			if (x is not null) {
				selectedIds.Add(x.FileModel.Id);
			}
		});

		env.GetService<SearchNavigationHistory>().GoBack();
		viewerSelector.SelectedViewerPane.Value = viewerSelector.DetailViewerViewModel;
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == (isTargetRemoved ? 2 : 3)
			&& env.LibraryVm.SelectedFile.Value is not null
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);

		selectedIds.ShouldBe([isTargetRemoved ? firstId : targetId]);
	}

	/// <summary>
	/// 3 件のファイルを登録して検索し、読み込みが終わるまで待ちます。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <param name="groupKey">グルーピングの条件。</param>
	private static void LoadThreeFiles(TestEnvironment env, GroupKey groupKey = GroupKey.None) {
		env.SeedMediaItems([
			(1, @"C:\FolderA\file1.jpg", @"C:\FolderA"),
			(2, @"C:\FolderA\file2.jpg", @"C:\FolderA"),
			(3, @"C:\FolderB\file3.jpg", @"C:\FolderB"),
		]);
		env.GroupSelector.CurrentGroupKey.Value = groupKey;
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.Files.Count == 3
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null);
	}

	/// <summary>
	/// 単語の検索条件を追加すると <see cref="SearchConditionManagerViewModel.HasRemovableConditions"/> が
	/// <see langword="true"/> になり、<see cref="SearchConditionManagerViewModel.ClearConditionsCommand"/> で外せることを検証します。
	/// </summary>
	[Fact]
	public void SearchConditionManagerViewModel_ClearConditionsCommand_RemovesWordConditions() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();

		manager.HasRemovableConditions.Value.ShouldBeFalse();

		manager.AddWordCondition("cat");
		env.WaitUntil(() => manager.HasRemovableConditions.Value);

		manager.ClearConditionsCommand.Execute(Unit.Default);
		env.WaitUntil(() => !manager.HasRemovableConditions.Value);
	}

	/// <summary>
	/// IME で入力した全角の「－」やマイナス記号「−」で始まる単語も除外の条件になり、
	/// 「、」で区切った入力はそれぞれの単語の条件になることを検証します。
	/// </summary>
	[Fact]
	public void SearchConditionManagerViewModel_AcceptsFullWidthExclusionAndDelimiters() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var conditions = env.GetService<MediaContentLibrary>().SearchConditions;

		manager.AddWordCondition("－猫");
		env.WaitUntil(() => conditions.Count == 1);
		var fullWidth = conditions[0].ShouldBeOfType<WordSearchCondition>();
		fullWidth.Word.ShouldBe("猫");
		fullWidth.IsExcluded.ShouldBeTrue();

		manager.AddWordCondition("\u2212dog");
		env.WaitUntil(() => conditions.Count == 2);
		var minusSign = conditions[1].ShouldBeOfType<WordSearchCondition>();
		minusSign.Word.ShouldBe("dog");
		minusSign.IsExcluded.ShouldBeTrue();

		manager.TryAddDelimitedWordConditions("犬、鳥、う", null, out var remainder).ShouldBeTrue();
		remainder.ShouldBe("う");
		env.WaitUntil(() => conditions.Count == 4);
		conditions[2].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("犬");
		conditions[3].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("鳥");

		manager.TryAddDelimitedWordConditions("うさぎ", null, out remainder).ShouldBeFalse();
		remainder.ShouldBe("うさぎ");
	}

	/// <summary>
	/// 「＋ OR」で足した行に条件を入れると区切りで分かれた 2 行目になり、行を消すと区切りごと消えることと、
	/// 先頭が「-」の単語が除外の条件になることを検証します。
	/// </summary>
	[Fact]
	public void SearchConditionManagerViewModel_OrRows_AddAndRemove() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var conditions = env.GetService<MediaContentLibrary>().SearchConditions;

		manager.Rows.Count.ShouldBe(1);
		manager.AddWordCondition("-cat");
		env.WaitUntil(() => conditions.Count == 1);
		var excluded = conditions[0].ShouldBeOfType<WordSearchCondition>();
		excluded.Word.ShouldBe("cat");
		excluded.IsExcluded.ShouldBeTrue();

		var row = manager.AddOrRow();
		manager.Rows.Count.ShouldBe(2);
		row.IsPending.ShouldBeTrue();
		manager.AddOrRow().ShouldBeSameAs(row);

		manager.AddWordCondition("dog", row);
		env.WaitUntil(() => conditions.Count == 3 && manager.Rows.Count == 2 && manager.Rows[1].Items.Count == 1);
		conditions[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		conditions[2].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("dog");
		row.IsPending.ShouldBeFalse();

		manager.ToggleExcluded(manager.Rows[0].Items[0]);
		env.WaitUntil(() => conditions[0] is WordSearchCondition { IsExcluded: false });

		manager.RemoveRow(manager.Rows[1]);
		env.WaitUntil(() => conditions.Count == 1 && manager.Rows.Count == 1);
		conditions[0].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("cat");
	}

	/// <summary>
	/// 行削除で 2 行目のフォルダ条件も消えること、一括クリアでフォルダと OR 区切りが壊れないことを検証します。
	/// </summary>
	[Fact]
	public void SearchConditionManagerViewModel_RemoveRowAndClearConditions_PreserveOrStructure() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var dispatcher = env.GetService<ISearchConditionNotificationDispatcher>();
		var conditions = env.GetService<MediaContentLibrary>().SearchConditions;

		var folderA = new FolderSearchCondition { FolderPath = Path.Combine("media", "A") };
		var folderB = new FolderSearchCondition { FolderPath = Path.Combine("media", "B") };
		dispatcher.UpdateRequest.OnNext(list => {
			list.Add(folderA);
			list.Add(new WordSearchCondition { Word = "cat" });
			list.Add(new OrSeparatorSearchCondition());
			list.Add(folderB);
			list.Add(new WordSearchCondition { Word = "dog" });
		});
		env.WaitUntil(() => manager.Rows.Count == 2 && manager.HasRemovableConditions.Value);

		// 一括クリア: 単語だけ外れ、両行のフォルダと OR 区切りは残る
		manager.ClearConditionsCommand.Execute(Unit.Default);
		env.WaitUntil(() => conditions.Count == 3 && !manager.HasRemovableConditions.Value);
		conditions[0].ShouldBe(folderA);
		conditions[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		conditions[2].ShouldBe(folderB);

		// 行削除: 2 行目のフォルダごと消える
		manager.RemoveRow(manager.Rows[1]);
		env.WaitUntil(() => conditions.Count == 1 && manager.Rows.Count == 1);
		conditions[0].ShouldBe(folderA);
	}

	/// <summary>
	/// 「＋ OR」で未確定の 2 行目を作った状態で左ペインから 2 行目に条件を入れると、
	/// 3 行目が増殖せず 2 行目が確定行になり、選択肢一覧が正しく構築されることを検証します。
	/// </summary>
	[Fact]
	public void SearchConditionManagerViewModel_PendingRowPromotionAndRowTargetOptions_WorkAsExpected() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var folderVm = env.GetService<FolderRepositoryViewModel>();
		var conditions = env.GetService<MediaContentLibrary>().SearchConditions;

		manager.AddWordCondition("-cat");
		env.WaitUntil(() => conditions.Count == 1);

		var pending = manager.AddOrRow();
		manager.Rows.Count.ShouldBe(2);
		pending.IsPending.ShouldBeTrue();
		manager.HasMultipleRows.ShouldBeTrue();

		// 末尾が未確定行のときは「新しい OR 行に追加」は出ない
		var pendingOptions = manager.GetRowTargetOptions();
		pendingOptions.Count.ShouldBe(3);
		pendingOptions[0].Target.ShouldBe(SearchConditionRowTarget.ForRow(0));
		pendingOptions[1].Target.ShouldBe(SearchConditionRowTarget.ForRow(1));
		pendingOptions[1].Label.ShouldBe("SearchRowMenu_EmptyRowFormat");
		pendingOptions[2].Target.ShouldBe(SearchConditionRowTarget.ForAllRows(2));

		// 左ペインから未確定の 2 行目にフォルダを追加
		var folder = new MediaDeck.Core.Models.Repositories.Objects.FolderObject(null, Path.Combine("media", "Photos"), []);
		folderVm.ApplyFolderCondition(folder, SearchConditionRowTarget.ForRow(1));
		env.WaitUntil(() => conditions.Count == 3 && !pending.IsPending);

		manager.Rows.Count.ShouldBe(2);
		manager.Rows[1].Items.ShouldHaveSingleItem().SearchCondition.ShouldBeOfType<FolderSearchCondition>();

		// 確定 2 行になったので「新しい OR 行に追加」も出る
		var confirmedOptions = manager.GetRowTargetOptions();
		confirmedOptions.Count.ShouldBe(4);
		confirmedOptions[2].Target.ShouldBe(SearchConditionRowTarget.ForNewRow());
		confirmedOptions[3].Target.ShouldBe(SearchConditionRowTarget.ForAllRows(2));

		// 確定した行は残し、未確定の行だけを取り除く
		manager.RemovePendingRow();
		manager.Rows.Count.ShouldBe(2);
		manager.AddOrRow();
		manager.Rows.Count.ShouldBe(3);
		manager.RemovePendingRow();
		manager.Rows.Count.ShouldBe(2);

		// 追加先を指定せずにフォルダを選ぶと、ほかの行も含めて外し、そのフォルダだけにする
		folderVm.ApplyFolderCondition(folder);
		env.WaitUntil(() => conditions.Count == 1);
		conditions[0].ShouldBeOfType<FolderSearchCondition>().FolderPath.ShouldBe(folder.FolderPath);
		manager.Rows.Count.ShouldBe(1);
	}

	/// <summary>
	/// ステータスバーの件数表示が、読み込み途中は「読み込み済み / 総数」、全件読み込み後は総数だけになり、
	/// 検索時間がツールチップに出ることを検証します。
	/// </summary>
	[Fact]
	public void StatusBarViewModel_ItemCountText_ShowsPartialCountOnlyWhileLoading() {
		using var env = new TestEnvironment();
		env.SearchConfig.MaxLoadCount.Value = 1;
		env.SearchConfig.InitialLoadCount.Value = 1;
		env.SearchConfig.IncrementalLoadCount.Value = 1;
		var statusBar = env.GetService<StatusBarViewModel>();

		statusBar.ItemCountToolTip.Value.ShouldBeNull();

		var folderA = Path.Combine("media", "FolderA");
		env.SeedMediaItems([
			(1, Path.Combine(folderA, "a1.jpg"), folderA),
			(2, Path.Combine(folderA, "a2.jpg"), folderA),
		]);

		// 1/2 件読み込み済み。ツールチップは検索時間より後に更新されるため、ツールチップの更新まで待つ
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.LoadedCount.Value == 1
			&& env.LibraryVm.TotalCount.Value == 2
			&& statusBar.ItemCountToolTip.Value is not null
			&& ((ICommand)env.LibraryVm.LoadMoreCommand).CanExecute(null));
		statusBar.ItemCountText.Value.ShouldBe("StatusBar_PartialItemCountFormat");
		statusBar.ItemCountToolTip.Value.ShouldBe("StatusBar_SearchTimeFormat");

		// 2/2 件読み込み済み
		env.LibraryVm.LoadMoreCommand.Execute(Unit.Default);
		env.WaitUntil(() =>
			env.LibraryVm.LoadedCount.Value == 2
			&& !env.LibraryVm.CanLoadMore.Value
			&& !env.LibraryVm.IsLoadingMore.Value);
		statusBar.ItemCountText.Value.ShouldBe("StatusBar_ItemCountFormat");
	}

	/// <summary>
	/// 一覧でファイルを選ぶと、その情報がステータスバーに出て、検索し直して選択が外れると消えることを検証します。
	/// </summary>
	[Fact]
	public void StatusBarViewModel_SelectedFileInfo_FollowsSelection() {
		using var env = new TestEnvironment();
		var tab = env.GetService<TabContentViewModel>();
		var info = tab.StatusBarViewModel.SelectedFileInfo;
		var folder = Path.Combine("media", "FolderA");
		env.SeedMediaItems([
			(1, Path.Combine(folder, "a1.jpg"), folder),
			(2, Path.Combine(folder, "a2.jpg"), folder),
		]);
		env.LibraryVm.Reload();
		env.WaitUntil(() => env.LibraryVm.Files.Count == 2);
		info.HasItems.Value.ShouldBeFalse();

		env.LibraryVm.SelectedFiles.Value = [env.LibraryVm.Files[0]];
		info.Items.Value[0].Content.Text.ShouldBe(Path.GetFileName(env.LibraryVm.Files[0].FileModel.FilePath));

		env.LibraryVm.SelectedFiles.Value = [env.LibraryVm.Files[0], env.LibraryVm.Files[1]];
		info.Items.Value.Select(x => x.Content.Text).ShouldBe(["Details_Summary_SelectedCountFormat", "Details_Summary_TotalFormat"]);

		env.LibraryVm.Reload();
		env.WaitUntil(() => !info.HasItems.Value);
	}

	/// <summary>
	/// 検索前・検索完了後の <see cref="ViewerSelectorViewModel.IsSearchIndicatorVisible"/> /
	/// <see cref="ViewerSelectorViewModel.IsSearchingWithoutResults"/> と
	/// <see cref="StatusBarViewModel.ItemCountText"/> が正しく保たれることを検証します。
	/// </summary>
	[Fact]
	public void ViewerSelectorAndStatusBar_SearchIndicator_FalseWhenNotSearching() {
		using var env = new TestEnvironment();
		var viewerSelector = env.GetService<ViewerSelectorViewModel>();
		var statusBar = env.GetService<StatusBarViewModel>();

		// 最初の検索が始まる前は検索中表示はオフで、件数は 0 件と決まっていないため「検索中」になる（#400）
		viewerSelector.IsSearchIndicatorVisible.Value.ShouldBeFalse();
		viewerSelector.IsSearchingWithoutResults.Value.ShouldBeFalse();
		statusBar.ItemCountText.Value.ShouldBe("StatusBar_Searching");

		// 0 件で検索完了後（遅延タイマー 250ms 経過後も）検索中表示はオフのままで 0 件表示になる
		env.LibraryVm.Reload();
		env.WaitUntil(() =>
			env.LibraryVm.TotalCount.Value == 0
			&& env.LibraryVm.SearchElapsedMilliseconds.Value is not null
			&& !env.LibraryVm.IsSearching.Value);
		env.RunFor(TimeSpan.FromMilliseconds(300));
		viewerSelector.IsSearchIndicatorVisible.Value.ShouldBeFalse();
		viewerSelector.IsSearchingWithoutResults.Value.ShouldBeFalse();
		viewerSelector.IsEmptyResult.Value.ShouldBeTrue();
		statusBar.ItemCountText.Value.ShouldBe("StatusBar_ItemCountFormat");
	}

	/// <summary>
	/// アプリと同じ登録内容の DI コンテナと、UI スレッドの代わりのキューを持つテスト環境。
	/// アプリと同じ順番で動くよう、UI スレッドへ送られた処理は、<see cref="WaitUntil"/> などを呼んだときに、テストのスレッドで順に実行します。
	/// </summary>
	private sealed class TestEnvironment : IDisposable {
		private readonly ManualSynchronizationContext _uiThread = new();
		private readonly SqliteTestDbFactory _dbFactory = new();
		private readonly StubAppPathProvider _pathProvider = new();
		private readonly ServiceProvider _rootProvider;
		private readonly IServiceScope _scope;

		public TestEnvironment() {
			var services = new ServiceCollection();
			services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));

			global::MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.ViewModels.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Store.DIRegistration.AddGeneratedServices(services);

			services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
			services.AddSingleton<IAppPathProvider>(this._pathProvider);
			services.AddSingleton<IStringProvider, StubStringProvider>();

			services.AddSingleton<IUiDispatcher>(new QueueUiDispatcher(this._uiThread));

			var locationFactoryMock = new Mock<ILocationFactory>();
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

			this._rootProvider = services.BuildServiceProvider();
			this.SearchConfig = this._rootProvider.GetRequiredService<SearchConfigModel>();
			this.SearchConfig.InitialLoadCount.Value = 2;
			this.SearchConfig.IncrementalLoadCount.Value = 2;
			this.SearchConfig.MaxLoadCount.Value = 100;

			this._scope = this._rootProvider.CreateScope();
			this.TabState = this._scope.ServiceProvider.GetRequiredService<TabStateModel>();
			this.GroupSelector = this._scope.ServiceProvider.GetRequiredService<GroupSelector>();
			this.LibraryVm = this._scope.ServiceProvider.GetRequiredService<MediaContentLibraryViewModel>();
		}

		public SearchConfigModel SearchConfig {
			get;
		}

		public TabStateModel TabState {
			get;
		}

		public GroupSelector GroupSelector {
			get;
		}

		public MediaContentLibraryViewModel LibraryVm {
			get;
		}

		public T GetService<T>() where T : notnull {
			return this._scope.ServiceProvider.GetRequiredService<T>();
		}

		/// <summary>
		/// UI スレッドのキューを処理しながら、条件を満たすまで待ちます。
		/// </summary>
		/// <param name="condition">待つ条件。</param>
		public void WaitUntil(Func<bool> condition) {
			SpinWait.SpinUntil(() => {
				this._uiThread.RunAll();
				return condition();
			}, TestTimeouts.Wait).ShouldBeTrue();
		}

		/// <summary>
		/// UI スレッドのキューを処理しながら、処理が終わるまで待ちます。
		/// </summary>
		/// <param name="task">待つ処理。</param>
		public void WaitFor(Task task) {
			this.WaitUntil(() => task.IsCompleted);
			task.GetAwaiter().GetResult();
		}

		/// <summary>
		/// UI スレッドのキューを、指定した時間だけ処理し続けます。
		/// </summary>
		/// <param name="duration">処理する時間。</param>
		public void RunFor(TimeSpan duration) {
			SpinWait.SpinUntil(() => {
				this._uiThread.RunAll();
				return false;
			}, duration);
		}

		public void SeedMediaItems(IEnumerable<(long id, string filePath, string dirPath)> items) {
			using var db = this._dbFactory.CreateDbContext();
			foreach (var (id, filePath, dirPath) in items) {
				db.MediaItems.Add(new MediaItem {
					MediaItemId = id,
					FilePath = filePath,
					DirectoryPath = dirPath,
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
				});
			}
			db.SaveChanges();
		}

		public void Dispose() {
			this._scope.Dispose();
			this._rootProvider.Dispose();
			this._uiThread.Dispose();
			this._dbFactory.Dispose();
			this._pathProvider.Cleanup();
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