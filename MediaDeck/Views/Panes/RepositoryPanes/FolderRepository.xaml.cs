using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.FolderManager;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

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

	/// <summary>
	/// クリックしたフォルダで検索します。開閉の矢印や右クリック、矢印キーでの移動では呼ばれません。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー。</param>
	/// <param name="args">イベント引数。</param>
	private void FolderTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args) {
		if (args.InvokedItem is FolderObject folder) {
			this.SearchFolder(folder, sender.ContainerFromItem(folder) as FrameworkElement ?? sender);
		}
	}

	/// <summary>
	/// フォルダにフォーカスがあるときの Enter キーと Ctrl+Enter キーで、クリックと Ctrl+クリックと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.HandleValueSearchKey(e) && sender is FrameworkElement { Tag: FolderObject folder } item) {
			this.SearchFolder(folder, item);
		}
	}

	/// <summary>
	/// フォルダを選択し、Ctrl キーの状態に合わせて、そのフォルダだけで検索するか、今の条件に足します。
	/// </summary>
	/// <param name="folder">検索するフォルダ。</param>
	/// <param name="anchor">足す行を選ぶメニューの表示基準となる要素。</param>
	private void SearchFolder(FolderObject folder, FrameworkElement anchor) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		// Ctrl+クリックでは、このあとツリーが選択を外すため、クリックの処理が終わってから選ぶ
		this.DispatcherQueue.TryEnqueue(() => vm.SelectedFolder.Value = folder);
		ValueSearchHelper.Apply(anchor, null, vm.SearchConditionManagerViewModel, addTo => vm.ApplyFolderCondition(folder, addTo));
	}

	/// <summary>
	/// フォルダのコンテキストメニューを開く際に、パス形式に応じて各メニュー項目の有効状態を更新し、検索の項目を入れます。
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
		if (this.ViewModel is { } vm && flyout.Target is { Tag: FolderObject target }) {
			ValueSearchHelper.SetMenuItems(flyout, vm.SearchConditionManagerViewModel, addTo => vm.ApplyFolderCondition(target, addTo));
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