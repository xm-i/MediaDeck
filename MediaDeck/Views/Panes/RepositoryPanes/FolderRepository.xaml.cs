using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.FolderManager;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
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

	private void TreeViewItem_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		e.Handled = true;
		if (this.ViewModel is not { } vm) {
			return;
		}
		var folder = (sender as FrameworkElement)?.DataContext as FolderObject ?? vm.SelectedFolder.Value;
		if (folder == null) {
			return;
		}
		vm.SelectedFolder.Value = folder;
		if (!vm.HasMultipleSearchRows || sender is not FrameworkElement anchor) {
			vm.ApplyFolderCondition(folder);
			return;
		}
		SearchRowSelectionMenuHelper.Show(
			anchor,
			e.GetPosition(anchor),
			vm.GetSearchRowOptions(),
			target => vm.ApplyFolderCondition(folder, target));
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