using CommunityToolkit.Mvvm.DependencyInjection;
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
		this._viewModelDisposable.Disposable = null;
		this.TagListView.ItemsSource = null;
		this.GroupedTagsViewSource.Source = null;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(TagRepositoryViewModel? oldViewModel, TagRepositoryViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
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
	/// </summary>
	/// <param name="groups">表示するタググループ配列。</param>
	private void ApplyGroups(TagRepositoryGroup[] groups) {
		this.GroupedTagsViewSource.Source = groups;
		this.TagListView.ItemsSource = this.GroupedTagsViewSource.View;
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