using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 左サイドバーの「タグ」タブのビュー。
/// </summary>
public sealed partial class TagRepository {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="TagRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagRepository() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
	}

	/// <summary>
	/// タブを開いたときに、タグの使用数を最新にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TagRepository_Loaded(object sender, RoutedEventArgs e) {
		this.ViewModel?.Refresh();
	}

	/// <summary>
	/// タグをクリックしたら、そのタグで絞り込みます。Ctrl を押しながらのときは今の条件に AND で追加します。
	/// </summary>
	/// <param name="sender">クリックされたタグのボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void TagButton_Click(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: TagRepositoryItem item } || this.ViewModel is not { } vm) {
			return;
		}
		var isCtrlDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
		vm.SelectTag(item, isCtrlDown);
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムがタグの上に来たとき、タグを付けられることを示します。
	/// </summary>
	/// <param name="sender">ドロップ先のタグのボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void TagButton_DragOver(object sender, DragEventArgs e) {
		if (sender is not FrameworkElement { DataContext: TagRepositoryItem item } || !MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		e.AcceptedOperation = DataPackageOperation.Link;
		e.DragUIOverride.Caption = this._stringProvider.GetString("TagRepository_DropToTagCaption", item.TagName);
		e.Handled = true;
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムにタグを付けます。
	/// </summary>
	/// <param name="sender">ドロップ先のタグのボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void TagButton_Drop(object sender, DragEventArgs e) {
		if (sender is not FrameworkElement { DataContext: TagRepositoryItem item } || this.ViewModel is not { } vm) {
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