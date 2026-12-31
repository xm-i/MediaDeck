using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.FolderManager;
using MediaDeck.Views.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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
	/// 特定のリポジトリでだけ使うものの表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="type">開いているリポジトリの種別。</param>
	/// <param name="target">表示する対象のリポジトリの種別。</param>
	/// <returns>対象のリポジトリを開いているときだけ <see cref="Visibility.Visible"/>。</returns>
	private Visibility RepositoryVisibility(RepositoryType type, RepositoryType target) {
		return type == target ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 見出しの「表示オプション」ボタンの表示状態を返します（x:Bind 用）。オプションのないリポジトリと、一覧が空のときは隠します。
	/// </summary>
	/// <param name="type">開いているリポジトリの種別。</param>
	/// <param name="isFolderEmpty">フォルダの一覧が空かどうか。</param>
	/// <param name="isAlbumEmpty">アルバムの一覧が空かどうか。</param>
	/// <param name="isHistoryEmpty">閲覧履歴が空かどうか。</param>
	/// <returns>ボタンの表示状態。</returns>
	private Visibility OptionsButtonVisibility(RepositoryType type, bool isFolderEmpty, bool isAlbumEmpty, bool isHistoryEmpty) {
		var hasOptions = type switch {
			RepositoryType.Folder => !isFolderEmpty,
			RepositoryType.Album => !isAlbumEmpty,
			RepositoryType.History => !isHistoryEmpty,
			_ => false,
		};
		return hasOptions ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 「表示オプション」ボタンの、オンのオプションがあるときのアイコンの表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="type">開いているリポジトリの種別。</param>
	/// <param name="includeSubDirectories">「サブフォルダを含める」がオンかどうか。</param>
	/// <param name="showFolderGroupContents">「フォルダグループの中身も表示」がオンかどうか。</param>
	/// <param name="includeSubAlbums">「サブアルバムを含める」がオンかどうか。</param>
	/// <param name="showDuplicates">閲覧履歴の「重複を含める」がオンかどうか。</param>
	/// <returns>アイコンの表示状態。</returns>
	private Visibility OptionsOnIconVisibility(RepositoryType type, bool includeSubDirectories, bool showFolderGroupContents, bool includeSubAlbums, bool showDuplicates) {
		return IsAnyOptionOn(type, includeSubDirectories, showFolderGroupContents, includeSubAlbums, showDuplicates) ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 「表示オプション」ボタンの、オンのオプションがないときのアイコンの表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="type">開いているリポジトリの種別。</param>
	/// <param name="includeSubDirectories">「サブフォルダを含める」がオンかどうか。</param>
	/// <param name="showFolderGroupContents">「フォルダグループの中身も表示」がオンかどうか。</param>
	/// <param name="includeSubAlbums">「サブアルバムを含める」がオンかどうか。</param>
	/// <param name="showDuplicates">閲覧履歴の「重複を含める」がオンかどうか。</param>
	/// <returns>アイコンの表示状態。</returns>
	private Visibility OptionsOffIconVisibility(RepositoryType type, bool includeSubDirectories, bool showFolderGroupContents, bool includeSubAlbums, bool showDuplicates) {
		return IsAnyOptionOn(type, includeSubDirectories, showFolderGroupContents, includeSubAlbums, showDuplicates) ? Visibility.Collapsed : Visibility.Visible;
	}

	/// <summary>
	/// 開いているリポジトリに、オンのオプションがあるかどうかを返します。
	/// </summary>
	/// <param name="type">開いているリポジトリの種別。</param>
	/// <param name="includeSubDirectories">「サブフォルダを含める」がオンかどうか。</param>
	/// <param name="showFolderGroupContents">「フォルダグループの中身も表示」がオンかどうか。</param>
	/// <param name="includeSubAlbums">「サブアルバムを含める」がオンかどうか。</param>
	/// <param name="showDuplicates">閲覧履歴の「重複を含める」がオンかどうか。</param>
	/// <returns>1 つでもオンなら <see langword="true"/>。</returns>
	private static bool IsAnyOptionOn(RepositoryType type, bool includeSubDirectories, bool showFolderGroupContents, bool includeSubAlbums, bool showDuplicates) {
		return type switch {
			RepositoryType.Folder => includeSubDirectories || showFolderGroupContents,
			RepositoryType.Album => includeSubAlbums,
			RepositoryType.History => showDuplicates,
			_ => false,
		};
	}

	/// <summary>
	/// 場所（住所）ペインの並び替えボタンの表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="type">開いているリポジトリの種別。</param>
	/// <param name="isAddressEmpty">場所の一覧が空かどうか。</param>
	/// <returns>ボタンの表示状態。</returns>
	private Visibility AddressSortButtonVisibility(RepositoryType type, bool isAddressEmpty) {
		return type == RepositoryType.Address && !isAddressEmpty ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 場所（住所）ペインの並び順メニューを開くときに、現在の並び順をチェック状態で項目へ反映します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void AddressSortMenu_Opening(object sender, object e) {
		this.AddressSortMenu.Items.Clear();
		if (this.ViewModel?.AddressRepositoryViewModel is not { } vm) {
			return;
		}

		foreach (var order in new[] { AddressRepositorySortOrder.NorthToSouth, AddressRepositorySortOrder.Count, AddressRepositorySortOrder.Name }) {
			var item = new RadioMenuFlyoutItem {
				Text = vm.GetSortOrderDisplayName(order),
				GroupName = "AddressRepositorySortOrder",
				IsChecked = vm.SortOrder.Value == order,
			};
			item.Click += (_, _) => vm.SortOrder.Value = order;
			this.AddressSortMenu.Items.Add(item);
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

	/// <summary>
	/// メンテナンス画面の「地理データ」タブを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OpenGeocodingMaintenanceButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<MaintenanceWindow>(
			this,
			window => window.ViewModel.SelectTab(MaintenanceTab.Geocoding));
	}
}

/// <summary>
/// RepositorySelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class RepositorySelectorUserControl : UserControlBase<RepositorySelectorViewModel>;