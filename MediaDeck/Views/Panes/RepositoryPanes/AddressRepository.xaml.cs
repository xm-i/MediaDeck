using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 場所（住所）リポジトリペインのビュー。
/// </summary>
public sealed partial class AddressRepository : AddressRepositoryUserControl {
	/// <summary>
	/// <see cref="AddressRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public AddressRepository() {
		this.InitializeComponent();
	}

	private void TreeViewItem_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		e.Handled = true;
		this.SearchAddress(sender as FrameworkElement, e.GetPosition);
	}

	/// <summary>
	/// 住所ノードにフォーカスがあるときの Enter キーで、ダブルクリックと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (!KeyboardInputHelper.IsPlainEnter(e)) {
			return;
		}
		e.Handled = true;
		this.SearchAddress(sender as FrameworkElement, null);
	}

	/// <summary>
	/// ツリー項目の住所で検索します。検索条件の行が複数あるときは、適用する行を選ぶメニューを出します。
	/// </summary>
	/// <param name="anchor">操作されたツリー項目。</param>
	/// <param name="getPosition">メニューを出す位置を取得する処理。キーボード操作のように位置がない場合は <c>null</c>。</param>
	private void SearchAddress(FrameworkElement? anchor, Func<UIElement, Point>? getPosition) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		var address = anchor?.DataContext as AddressObject ?? anchor?.Tag as AddressObject ?? vm.SelectedAddress.Value;
		if (address is null) {
			return;
		}
		vm.SelectedAddress.Value = address;
		if (!vm.HasMultipleSearchRows || anchor is null) {
			vm.ApplyAddressCondition(address);
			return;
		}
		SearchRowSelectionMenuHelper.Show(
			anchor,
			getPosition?.Invoke(anchor),
			vm.GetSearchRowOptions(),
			target => vm.ApplyAddressCondition(address, target));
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
/// <see cref="AddressRepository"/> の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class AddressRepositoryUserControl : UserControlBase<AddressRepositoryViewModel>;