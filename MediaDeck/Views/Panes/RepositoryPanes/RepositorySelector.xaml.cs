using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.FolderManager;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 左ペインに、選択中のリポジトリを表示するビュー。切り替えは <see cref="LeftPanes.LeftPaneActivityBar"/> で行います。
/// </summary>
public sealed partial class RepositorySelector {
	/// <summary>
	/// <see cref="RepositorySelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public RepositorySelector() {
		this.InitializeComponent();
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(RepositorySelectorViewModel? oldViewModel, RepositorySelectorViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		newViewModel?.LoadCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// 見出しの「フォルダ管理」ボタンの表示状態を返します（x:Bind 用）。フォルダを開いているときだけ表示します。
	/// </summary>
	/// <param name="repositoryType">開いているリポジトリの種別。</param>
	/// <returns>ボタンの表示状態。</returns>
	private Visibility FolderManagerButtonVisibility(RepositoryType repositoryType) {
		return repositoryType == RepositoryType.Folder ? Visibility.Visible : Visibility.Collapsed;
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
/// RepositorySelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class RepositorySelectorUserControl : UserControlBase<RepositorySelectorViewModel>;