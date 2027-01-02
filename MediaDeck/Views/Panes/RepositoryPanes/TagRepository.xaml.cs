using System.Collections.Generic;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Tags;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 左ペインの「タグ」のビュー。
/// </summary>
public sealed partial class TagRepository {
	private const long JumpSyncSuppressionMs = 400;

	private readonly IStringProvider _stringProvider;
	private readonly SerialDisposable _viewModelDisposable = new();
	private ItemsStackPanel? _itemsStackPanel;
	private ScrollViewer? _listScrollViewer;
	private string? _lastAppliedFilterText;
	private TagRepositorySortOrder? _lastAppliedSortOrder;
	private bool? _lastAppliedIsGrouped;
	private int _scrollRestoreVersion;
	private int _lastSyncedFirstVisibleIndex = -1;
	private long _suppressActiveGroupSyncUntilTick;
	private int _jumpRequestVersion;
	private bool _isGroupJumpFlyoutOpen;

	/// <summary>
	/// <see cref="TagRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagRepository() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
	}

	/// <summary>
	/// タブを開いたときに、タグの使用数を最新にし、ViewModel の一覧変更を購読します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagRepository_Loaded(object sender, RoutedEventArgs e) {
		this.TryAttachListScrollViewer();
		this.ViewModel?.Refresh();
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// コントロールがアンロードされたときに、購読とリストソースを解放します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagRepository_Unloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this._scrollRestoreVersion++;
		this._jumpRequestVersion++;
		this.ResetLastAppliedState();
		this._lastSyncedFirstVisibleIndex = -1;
		this._isGroupJumpFlyoutOpen = false;
		this.GroupJumpFlyout.Hide();
		if (this.TagContentGrid.Resources["TagContextMenu"] is MenuFlyout flyout) {
			flyout.Hide();
		}
		this.DetachListScrollViewer();
		this._itemsStackPanel = null;
		this._viewModelDisposable.Disposable = null;
		this.TagListView.ItemsSource = null;
		this.GroupedTagsViewSource.Source = null;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(TagRepositoryViewModel? oldViewModel, TagRepositoryViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._scrollRestoreVersion++;
		this._jumpRequestVersion++;
		this.ResetLastAppliedState();
		this._lastSyncedFirstVisibleIndex = -1;
		if (this.IsLoaded) {
			newViewModel?.Refresh();
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// スクロール維持判定に用いる前回適用状態のキャッシュをリセットします。
	/// </summary>
	private void ResetLastAppliedState() {
		this._lastAppliedFilterText = null;
		this._lastAppliedSortOrder = null;
		this._lastAppliedIsGrouped = null;
	}

	/// <summary>
	/// ViewModel の一覧変更・アクティブグループ・ガイド表示状態を購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(TagRepositoryViewModel? viewModel) {
		if (viewModel is null) {
			this._scrollRestoreVersion++;
			this._jumpRequestVersion++;
			this.ResetLastAppliedState();
			this._lastSyncedFirstVisibleIndex = -1;
			this._isGroupJumpFlyoutOpen = false;
			this.GroupJumpFlyout.Hide();
			this._viewModelDisposable.Disposable = null;
			this.TagListView.ItemsSource = null;
			this.GroupedTagsViewSource.Source = null;
			return;
		}

		var disposables = new CompositeDisposable();
		viewModel.ListChanged
			.Subscribe(_ => this.ApplyListSource(viewModel))
			.AddTo(disposables);
		viewModel.ActiveGroup
			.Subscribe(group => this.SyncSelectedJumpGroup(group, scrollIntoView: true))
			.AddTo(disposables);
		viewModel.ShowGroupJumpButton
			.Where(show => !show)
			.Subscribe(_ => this.GroupJumpFlyout.Hide())
			.AddTo(disposables);
		viewModel.OpenTagManagerRequested
			.Subscribe(this.OpenTagManagerWindow)
			.AddTo(disposables);
		this._viewModelDisposable.Disposable = disposables;

		this.ApplyListSource(viewModel);
	}

	/// <summary>
	/// 現在のグループ化設定に応じて、タグ一覧を <see cref="ListView"/> に反映します。
	/// 絞り込み・並び順・グループ化設定が同じまま件数や構成が更新された場合は、現在のスクロール位置を維持します。
	/// </summary>
	/// <param name="viewModel">表示元となる ViewModel。</param>
	private void ApplyListSource(TagRepositoryViewModel viewModel) {
		var currentFilter = viewModel.FilterText.Value?.Trim() ?? string.Empty;
		var currentSort = viewModel.SortOrder.Value;
		var currentGrouped = viewModel.IsGrouped.Value;

		var shouldPreserveScroll = string.Equals(this._lastAppliedFilterText, currentFilter, StringComparison.Ordinal)
			&& this._lastAppliedSortOrder == currentSort
			&& this._lastAppliedIsGrouped == currentGrouped;
		this._lastAppliedFilterText = currentFilter;
		this._lastAppliedSortOrder = currentSort;
		this._lastAppliedIsGrouped = currentGrouped;

		this.TryAttachListScrollViewer();
		var scrollViewer = this._listScrollViewer;
		var savedOffset = shouldPreserveScroll ? (scrollViewer?.VerticalOffset ?? 0) : 0;
		var version = ++this._scrollRestoreVersion;
		this._jumpRequestVersion++;
		this._lastSyncedFirstVisibleIndex = -1;

		bool hasItems;
		if (currentGrouped) {
			var groups = viewModel.Groups.Value;
			this.GroupedTagsViewSource.Source = groups;
			this.TagListView.ItemsSource = this.GroupedTagsViewSource.View;
			hasItems = groups.Length > 0;
		} else {
			var flatItems = viewModel.FlatItems.Value;
			this.TagListView.ItemsSource = flatItems;
			this.GroupedTagsViewSource.Source = null;
			hasItems = flatItems.Length > 0;
		}

		if (shouldPreserveScroll && savedOffset > 0 && scrollViewer is not null && hasItems) {
			this.RestoreScrollOffset(scrollViewer, savedOffset, version);
		} else if (!shouldPreserveScroll && scrollViewer is not null) {
			scrollViewer.ChangeView(null, 0, null, disableAnimation: true);
		}

		if (currentGrouped) {
			this.SyncSelectedJumpGroup(viewModel.ActiveGroup.Value, scrollIntoView: false);
			this.EnqueueViewportSync();
		}
	}

	/// <summary>
	/// <see cref="ListView"/> のソース差し替え後に縦スクロール位置を復元します。
	/// </summary>
	/// <param name="scrollViewer">対象のスクロールビューア。</param>
	/// <param name="savedOffset">退避した縦スクロール位置。</param>
	/// <param name="version">復元キャンセル判定用の世代番号。</param>
	private void RestoreScrollOffset(ScrollViewer scrollViewer, double savedOffset, int version) {
		this.TagListView.UpdateLayout();
		if (scrollViewer.ScrollableHeight > 0) {
			scrollViewer.ChangeView(null, Math.Min(savedOffset, scrollViewer.ScrollableHeight), null, disableAnimation: true);
			return;
		}

		this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal, () => {
			if (this._scrollRestoreVersion != version || !this.IsLoaded) {
				return;
			}
			var currentScrollViewer = this.TagListView.FindDescendant<ScrollViewer>();
			if (currentScrollViewer is { ScrollableHeight: > 0 }) {
				currentScrollViewer.ChangeView(null, Math.Min(savedOffset, currentScrollViewer.ScrollableHeight), null, disableAnimation: true);
			}
		});
	}

	/// <summary>
	/// 並び順メニューを開くときに、現在の並び順をチェック状態で項目へ反映します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void SortMenu_Opening(object sender, object e) {
		this.SortMenu.Items.Clear();
		if (this.ViewModel is not { } vm) {
			return;
		}

		foreach (var order in new[] { TagRepositorySortOrder.Count, TagRepositorySortOrder.Name }) {
			var item = new RadioMenuFlyoutItem {
				Text = vm.GetSortOrderDisplayName(order),
				GroupName = "TagRepositorySortOrder",
				IsChecked = vm.SortOrder.Value == order,
			};
			item.Click += (_, _) => vm.SortOrder.Value = order;
			this.SortMenu.Items.Add(item);
		}
	}

	/// <summary>
	/// <see cref="TagListView"/> のパネルがロードされた際に参照を保持し、スクロール位置追従を初期化します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagItemsStackPanel_Loaded(object sender, RoutedEventArgs e) {
		this._itemsStackPanel = (ItemsStackPanel)sender;
		this.TryAttachListScrollViewer();
		this.EnqueueViewportSync();
	}

	/// <summary>
	/// <see cref="TagListView"/> 内部の <see cref="ScrollViewer"/> を取得し、スクロール変更イベントを購読します。
	/// </summary>
	private void TryAttachListScrollViewer() {
		if (this._listScrollViewer is not null) {
			return;
		}
		this._listScrollViewer = this.TagListView.FindDescendant<ScrollViewer>();
		if (this._listScrollViewer is { } sv) {
			sv.ViewChanged += this.ListScrollViewer_ViewChanged;
		}
	}

	/// <summary>
	/// <see cref="TagListView"/> 内部の <see cref="ScrollViewer"/> からのイベント購読を解除します。
	/// </summary>
	private void DetachListScrollViewer() {
		if (this._listScrollViewer is { } sv) {
			sv.ViewChanged -= this.ListScrollViewer_ViewChanged;
			this._listScrollViewer = null;
		}
	}

	/// <summary>
	/// タグ一覧のスクロール時に、現在表示されている先頭カテゴリをガイドへ追従させます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ListScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) {
		if (Environment.TickCount64 < this._suppressActiveGroupSyncUntilTick) {
			return;
		}
		this.SyncActiveGroupFromViewport();
	}

	/// <summary>
	/// 次ディスパッチャターンで現在表示領域の先頭カテゴリ同期を予約します。
	/// </summary>
	private void EnqueueViewportSync() {
		this.DispatcherQueue.TryEnqueue(() => {
			if (!this.IsLoaded || this.ViewModel is null) {
				return;
			}
			if (Environment.TickCount64 < this._suppressActiveGroupSyncUntilTick) {
				return;
			}
			this.SyncActiveGroupFromViewport();
		});
	}

	/// <summary>
	/// 先頭可視アイテムのインデックスから現在のカテゴリを特定し、アクティブグループを更新します。
	/// </summary>
	private void SyncActiveGroupFromViewport() {
		if (this.ViewModel is not { IsGrouped.Value: true } vm) {
			return;
		}
		var firstIndex = this._itemsStackPanel?.FirstVisibleIndex ?? -1;
		if (firstIndex < 0 || firstIndex == this._lastSyncedFirstVisibleIndex || firstIndex >= this.TagListView.Items.Count) {
			return;
		}

		this._lastSyncedFirstVisibleIndex = firstIndex;
		if (this.TagListView.Items[firstIndex] is TagRepositoryItem item) {
			vm.UpdateActiveGroupForItem(item);
		}
	}

	/// <summary>
	/// グループ化遷移ガイドのフライアウトを開いたときに、現在のカテゴリが見える位置までスクロールします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void GroupJumpFlyout_Opened(object? sender, object e) {
		this._isGroupJumpFlyoutOpen = true;
		this.DispatcherQueue.TryEnqueue(this.BringActiveGroupIntoView);
	}

	/// <summary>
	/// グループ化遷移ガイドのフライアウトを閉じたときに、開閉フラグを更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void GroupJumpFlyout_Closed(object? sender, object e) {
		this._isGroupJumpFlyoutOpen = false;
	}

	/// <summary>
	/// ガイド内の現在選択されているカテゴリを表示範囲内へスクロールします。
	/// </summary>
	private void BringActiveGroupIntoView() {
		this.SyncSelectedJumpGroup(this.ViewModel?.ActiveGroup.Value, scrollIntoView: true);
	}

	/// <summary>
	/// ガイドの選択状態およびスクロール位置を現在アクティブなカテゴリへ同期します。
	/// </summary>
	/// <param name="group">選択するグループ。</param>
	/// <param name="scrollIntoView">表示範囲に入るようスクロールする場合は <c>true</c>。</param>
	private void SyncSelectedJumpGroup(TagRepositoryGroup? group, bool scrollIntoView) {
		if (!ReferenceEquals(this.GroupJumpListView.SelectedItem, group)) {
			this.GroupJumpListView.SelectedItem = group;
		}
		if (!scrollIntoView || group is null || !this._isGroupJumpFlyoutOpen || !this.GroupJumpListView.IsLoaded) {
			return;
		}
		if (this.GroupJumpListView.ContainerFromItem(group) is FrameworkElement container) {
			container.StartBringIntoView();
			return;
		}
		// 仮想化でまだコンテナーが無いときは、一覧側でスクロールしてから次のフレームで位置を合わせる
		this.GroupJumpListView.ScrollIntoView(group);
		this.GroupJumpListView.DispatcherQueue.TryEnqueue(() => {
			if (this._isGroupJumpFlyoutOpen
				&& this.GroupJumpListView.IsLoaded
				&& ReferenceEquals(this.ViewModel?.ActiveGroup.Value, group)
				&& this.GroupJumpListView.ContainerFromItem(group) is FrameworkElement delayedContainer) {
				delayedContainer.StartBringIntoView();
			}
		});
	}

	/// <summary>
	/// ガイド一覧でクリックされたカテゴリへジャンプします。続けて選べるよう、ドロップダウンは開いたままにします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">クリックされたアイテムのイベント引数。</param>
	private void GroupJumpListView_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is TagRepositoryGroup group) {
			this.JumpToGroup(group);
		}
	}

	/// <summary>
	/// 指定したカテゴリの先頭へタグ一覧をスクロールジャンプします。
	/// </summary>
	/// <param name="group">ジャンプ先のカテゴリグループ。</param>
	private void JumpToGroup(TagRepositoryGroup group) {
		if (this.ViewModel is not { IsGrouped.Value: true } vm || group.Tags.Count == 0) {
			return;
		}

		var firstItem = group.Tags[0];
		var version = ++this._jumpRequestVersion;
		this._suppressActiveGroupSyncUntilTick = Environment.TickCount64 + JumpSyncSuppressionMs;
		this._lastSyncedFirstVisibleIndex = -1;
		vm.ActiveGroup.Value = group;

		var groups = vm.Groups.Value;
		if (groups.Length > 0 && ReferenceEquals(groups[0], group) && this._listScrollViewer is { } scrollViewer) {
			scrollViewer.ChangeView(null, 0, null, disableAnimation: true);
			return;
		}

		this.TagListView.ScrollIntoView(firstItem, ScrollIntoViewAlignment.Leading);

		// 仮想化未生成領域への長距離ジャンプ時の位置ズレを次フレームで 1 回補正する
		this.DispatcherQueue.TryEnqueue(() => {
			if (!this.IsLoaded || version != this._jumpRequestVersion || this.ViewModel is not { IsGrouped.Value: true }) {
				return;
			}
			var firstIndex = this._itemsStackPanel?.FirstVisibleIndex ?? -1;
			if (firstIndex < 0
				|| firstIndex >= this.TagListView.Items.Count
				|| !ReferenceEquals(this.TagListView.Items[firstIndex], firstItem)) {
				this.TagListView.ScrollIntoView(firstItem, ScrollIntoViewAlignment.Leading);
			}
		});
	}

	/// <summary>
	/// クリックしたタグで検索します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">クリックされたアイテムのイベント引数。</param>
	private void TagListView_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is TagRepositoryItem item) {
			this.SearchTag(item, this.TagListView.ContainerFromItem(item) as FrameworkElement ?? this.TagListView);
		}
	}

	/// <summary>
	/// タグにフォーカスがあるときの Enter キーと Ctrl+Enter キーで、クリックと Ctrl+クリックと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagListView_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.OriginalSource is ListViewItem container
			&& this.TagListView.ItemFromContainer(container) is TagRepositoryItem item
			&& KeyboardInputHelper.HandleValueSearchKey(e)) {
			this.SearchTag(item, container);
		}
	}

	/// <summary>
	/// Ctrl キーの状態に合わせて、タグだけで検索するか、今の条件に足します。
	/// </summary>
	/// <param name="item">検索するタグ。</param>
	/// <param name="anchor">足す行を選ぶメニューの表示基準となる要素。</param>
	private void SearchTag(TagRepositoryItem item, FrameworkElement anchor) {
		if (this.ViewModel is { } vm) {
			ValueSearchHelper.Apply(anchor, null, vm.SearchConditionManagerViewModel, addTo => vm.SelectTag(item, addTo));
		}
	}

	/// <summary>
	/// タグ一覧・カテゴリヘッダー・空白領域でコンテキストメニューが要求されたときに、対象に応じた初期選択情報を持たせてメニューを表示します。
	/// </summary>
	/// <param name="sender">イベント発生元のコンテナ要素。</param>
	/// <param name="args">イベント引数。</param>
	private void TagContentGrid_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		if (this.TagContentGrid.Resources["TagContextMenu"] is not MenuFlyout flyout
			|| flyout.Items.OfType<MenuFlyoutItem>().LastOrDefault() is not { } openMenuItem) {
			return;
		}
		if (!this.TryResolveContextTarget(args.OriginalSource as DependencyObject, sender, out var request, out var item, out var anchor)) {
			return;
		}

		openMenuItem.Tag = request;
		ValueSearchHelper.SetMenuItems(flyout, vm.SearchConditionManagerViewModel, item is null ? null : addTo => vm.SelectTag(item, addTo));
		if (args.TryGetPosition(sender, out var point)) {
			flyout.ShowAt(sender, new FlyoutShowOptions { Position = point });
		} else {
			flyout.ShowAt(anchor);
		}
		args.Handled = true;
	}

	/// <summary>
	/// コンテキストメニューの操作元要素から、対象のタグ、タグ管理の初期選択リクエスト、表示アンカーを解決します。
	/// ボタンやスクロールバー上の場合は <c>false</c> を返してメニュー表示を抑止します。
	/// </summary>
	/// <param name="source">イベント発生元のビジュアル要素。</param>
	/// <param name="root">探索を打ち切る親要素。</param>
	/// <param name="request">解決された初期選択リクエスト。</param>
	/// <param name="item">対象のタグ。カテゴリの見出しや空白領域の場合は <c>null</c>。</param>
	/// <param name="anchor">キーボード起動時などに用いる表示基準要素。</param>
	/// <returns>コンテキストメニューを表示する場合は <c>true</c>。</returns>
	private bool TryResolveContextTarget(
		DependencyObject? source,
		DependencyObject root,
		out TagManagerOpenRequest request,
		out TagRepositoryItem? item,
		out FrameworkElement anchor) {
		item = null;
		TagManagerOpenRequest? resolvedRequest = null;
		FrameworkElement? resolvedAnchor = null;
		var current = source;
		while (current is not null && !ReferenceEquals(current, root)) {
			if (current is ButtonBase or ScrollBar) {
				request = TagManagerOpenRequest.Default;
				anchor = this.TagContentGrid;
				return false;
			}
			if (current is ListViewItem listViewItem) {
				if (resolvedRequest is null && this.TagListView.ItemFromContainer(listViewItem) is TagRepositoryItem containerItem) {
					resolvedRequest = TagManagerOpenRequest.ForTag(containerItem.Model.TagId);
					item = containerItem;
				}
				resolvedAnchor = listViewItem;
				break;
			}
			if (current is ListViewHeaderItem headerItem) {
				var headerGroup = headerItem.Content as TagRepositoryGroup ?? headerItem.DataContext as TagRepositoryGroup;
				if (resolvedRequest is null && headerGroup is not null) {
					resolvedRequest = TagManagerOpenRequest.ForCategory(headerGroup.CategoryId);
				}
				resolvedAnchor = headerItem;
				break;
			}
			if (resolvedRequest is null && current is FrameworkElement element) {
				if (element.Tag is TagRepositoryItem tagItem) {
					resolvedRequest = TagManagerOpenRequest.ForTag(tagItem.Model.TagId);
					item = tagItem;
					resolvedAnchor ??= element;
				} else if (element.Tag is TagRepositoryGroup tagGroup) {
					resolvedRequest = TagManagerOpenRequest.ForCategory(tagGroup.CategoryId);
					resolvedAnchor ??= element;
				}
			}
			current = VisualTreeHelper.GetParent(current);
		}

		request = resolvedRequest ?? TagManagerOpenRequest.Default;
		anchor = resolvedAnchor ?? this.TagContentGrid;
		return true;
	}

	/// <summary>
	/// コンテキストメニューから「タグ管理を開く」が選択されたときに、ViewModel へ要求を通知します。
	/// </summary>
	/// <param name="sender">イベント発生元のメニュー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void OpenTagManagerMenuItem_Click(object sender, RoutedEventArgs e) {
		var request = (sender as FrameworkElement)?.Tag as TagManagerOpenRequest;
		this.ViewModel?.RequestOpenTagManager(request);
	}

	/// <summary>
	/// リクエストされたタグまたはカテゴリを初期選択した状態でタグ管理ウィンドウを開きます。
	/// </summary>
	/// <param name="request">初期選択リクエスト。</param>
	private void OpenTagManagerWindow(TagManagerOpenRequest request) {
		var windowService = Ioc.Default.GetRequiredService<IWindowService>();
		windowService.ActivateCentered<TagManagerWindow>(this, window => {
			if (request.TagId is { } tagId) {
				window.ViewModel.SelectTag(tagId);
			} else if (request.SelectCategory) {
				window.ViewModel.SelectTagCategory(request.CategoryId);
			}
		});
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムがタグの上に来たとき、タグを付けられることを示します。
	/// </summary>
	/// <param name="sender">ドロップ先のタグの要素。</param>
	/// <param name="e">イベント引数。</param>
	private void TagItem_DragOver(object sender, DragEventArgs e) {
		if (sender is not FrameworkElement { Tag: TagRepositoryItem item } || !MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		e.AcceptedOperation = DataPackageOperation.Copy;
		e.DragUIOverride.Caption = this._stringProvider.GetString("TagRepository_DropToTagCaption", item.TagName);
		e.Handled = true;
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムにタグを付けます。
	/// </summary>
	/// <param name="sender">ドロップ先のタグの要素。</param>
	/// <param name="e">イベント引数。</param>
	private async void TagItem_Drop(object sender, DragEventArgs e) {
		if (sender is not FrameworkElement { Tag: TagRepositoryItem item } || this.ViewModel is not { } vm || !MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		e.Handled = true;
		var dataView = e.DataView;
		var deferral = e.GetDeferral();
		await UiActionHelper.RunSafelyAsync(async () => {
			IReadOnlyList<long> ids;
			try {
				ids = await MediaItemDragData.GetMediaItemIdsAsync(dataView);
			} finally {
				deferral.Complete();
			}
			if (ids.Count == 0) {
				return;
			}
			await vm.AddTagToItemsAsync(item, ids);
		}, "タグの付与");
	}
}

/// <summary>
/// TagRepository の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class TagRepositoryUserControl : UserControlBase<TagRepositoryViewModel>;