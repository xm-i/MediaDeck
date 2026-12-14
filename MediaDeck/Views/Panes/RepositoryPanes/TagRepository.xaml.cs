using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Interfaces;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 左サイドバーの「タグ」タブのビュー。
/// </summary>
public sealed partial class TagRepository {
	private readonly IStringProvider _stringProvider;
	private readonly SerialDisposable _viewModelDisposable = new();
	private string? _lastAppliedFilterText;
	private int _scrollRestoreVersion;

	/// <summary>
	/// <see cref="TagRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagRepository() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
	}

	/// <summary>
	/// タブを開いたときに、タグの使用数を最新にし、ViewModel のグループ一覧を購読します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagRepository_Loaded(object sender, RoutedEventArgs e) {
		this.ViewModel?.Refresh();
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// コントロールがアンロードされたときに、購読とリストソースを解放します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagRepository_Unloaded(object sender, RoutedEventArgs e) {
		this._scrollRestoreVersion++;
		this._lastAppliedFilterText = null;
		this._viewModelDisposable.Disposable = null;
		this.TagListView.ItemsSource = null;
		this.GroupedTagsViewSource.Source = null;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(TagRepositoryViewModel? oldViewModel, TagRepositoryViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._scrollRestoreVersion++;
		this._lastAppliedFilterText = null;
		if (this.IsLoaded) {
			newViewModel?.Refresh();
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// ViewModel のグループ一覧の変更を購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(TagRepositoryViewModel? viewModel) {
		if (viewModel is null) {
			this._scrollRestoreVersion++;
			this._lastAppliedFilterText = null;
			this._viewModelDisposable.Disposable = null;
			this.TagListView.ItemsSource = null;
			this.GroupedTagsViewSource.Source = null;
			return;
		}

		var disposables = new CompositeDisposable();
		viewModel.Groups
			.Subscribe(this.ApplyGroups)
			.AddTo(disposables);
		this._viewModelDisposable.Disposable = disposables;
	}

	/// <summary>
	/// グループ化されたタグ一覧を <see cref="CollectionViewSource"/> と <see cref="ListView"/> に反映します。
	/// 同じ絞り込み条件のまま並び替え等で再構築された場合は、現在のスクロール位置を維持します。
	/// </summary>
	/// <param name="groups">表示するタググループ配列。</param>
	private void ApplyGroups(TagRepositoryGroup[] groups) {
		var currentFilter = this.ViewModel?.FilterText.Value?.Trim() ?? string.Empty;
		var shouldPreserveScroll = string.Equals(this._lastAppliedFilterText, currentFilter, StringComparison.Ordinal);
		this._lastAppliedFilterText = currentFilter;

		var scrollViewer = shouldPreserveScroll ? this.TagListView.FindDescendant<ScrollViewer>() : null;
		var savedOffset = scrollViewer?.VerticalOffset ?? 0;
		var version = ++this._scrollRestoreVersion;

		this.GroupedTagsViewSource.Source = groups;
		this.TagListView.ItemsSource = this.GroupedTagsViewSource.View;

		if (shouldPreserveScroll && savedOffset > 0 && scrollViewer is not null && groups.Length > 0) {
			this.RestoreScrollOffset(scrollViewer, savedOffset, version);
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
	/// タグをクリックしたら、そのタグで絞り込みます。Ctrl を押しながらのときは今の条件に AND で追加します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">クリックされたアイテムのイベント引数。</param>
	private void TagListView_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is not TagRepositoryItem item || this.ViewModel is not { } vm) {
			return;
		}
		var isCtrlDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
		vm.SelectTag(item, isCtrlDown);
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
		if (sender is not FrameworkElement { Tag: TagRepositoryItem item } || this.ViewModel is not { } vm) {
			return;
		}
		var ids = MediaItemDragData.GetMediaItemIds(e.DataView);
		if (ids.Count == 0) {
			return;
		}
		e.Handled = true;
		await UiActionHelper.RunSafelyAsync(() => vm.AddTagToItemsAsync(item, ids), "タグの付与");
	}
}

/// <summary>
/// TagRepository の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class TagRepositoryUserControl : UserControlBase<TagRepositoryViewModel>;