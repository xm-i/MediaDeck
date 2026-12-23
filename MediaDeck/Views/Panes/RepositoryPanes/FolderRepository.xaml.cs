using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.FolderManager;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// フォルダリポジトリペインのビュー。
/// </summary>
public sealed partial class FolderRepository {
	/// <summary>
	/// <see cref="FolderRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FolderRepository() {
		this.InitializeComponent();
	}

	private void TreeViewItem_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		e.Handled = true;
		this.SearchFolder(sender as FrameworkElement, e.GetPosition);
	}

	/// <summary>
	/// フォルダにフォーカスがあるときの Enter キーで、ダブルクリックと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (!KeyboardInputHelper.IsPlainEnter(e)) {
			return;
		}
		e.Handled = true;
		this.SearchFolder(sender as FrameworkElement, null);
	}

	/// <summary>
	/// ツリー項目のフォルダで検索します。検索条件の行が複数あるときは、適用する行を選ぶメニューを出します。
	/// </summary>
	/// <param name="anchor">操作されたツリー項目。</param>
	/// <param name="getPosition">メニューを出す位置を取得する処理。キーボード操作のように位置がない場合は <c>null</c>。</param>
	private void SearchFolder(FrameworkElement? anchor, Func<UIElement, Point>? getPosition) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		var folder = anchor?.DataContext as FolderObject ?? anchor?.Tag as FolderObject ?? vm.SelectedFolder.Value;
		if (folder == null) {
			return;
		}
		vm.SelectedFolder.Value = folder;
		if (!vm.HasMultipleSearchRows || anchor is null) {
			vm.ApplyFolderCondition(folder);
			return;
		}
		SearchRowSelectionMenuHelper.Show(
			anchor,
			getPosition?.Invoke(anchor),
			vm.GetSearchRowOptions(),
			target => vm.ApplyFolderCondition(folder, target));
	}

	/// <summary>
	/// フォルダのコンテキストメニューを開く際に、パス形式に応じて各メニュー項目の有効状態を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元のメニュー。</param>
	/// <param name="e">イベント引数。</param>
	private void FolderContextMenu_Opening(object sender, object e) {
		if (sender is not MenuFlyout flyout) {
			return;
		}
		foreach (var item in flyout.Items.OfType<MenuFlyoutItem>()) {
			item.IsEnabled = item.Tag is FolderObject folder && FolderRepositoryViewModel.CanOpenInExplorer(folder);
		}
	}

	/// <summary>
	/// コンテキストメニューから対象フォルダをエクスプローラーで開きます。
	/// </summary>
	/// <param name="sender">イベント発生元のメニュー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void OpenInExplorerMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: FolderObject folder }) {
			this.ViewModel?.OpenInExplorer(folder);
		}
	}

	/// <summary>
	/// フォルダ管理ウィンドウを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OpenFolderManagerButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<FolderManagerWindow>(this);
	}
}

/// <summary>
/// FolderRepository の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class FolderRepositoryUserControl : UserControlBase<FolderRepositoryViewModel>;