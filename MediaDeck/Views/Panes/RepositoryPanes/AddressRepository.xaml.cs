using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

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

	/// <summary>
	/// クリックした住所で検索します。開閉の矢印や右クリック、矢印キーでの移動では呼ばれません。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー。</param>
	/// <param name="args">イベント引数。</param>
	private void AddressTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args) {
		if (args.InvokedItem is AddressObject address) {
			this.SearchAddress(address, sender.ContainerFromItem(address) as FrameworkElement ?? sender);
		}
	}

	/// <summary>
	/// 住所ノードにフォーカスがあるときの Enter キーと Ctrl+Enter キーで、クリックと Ctrl+クリックと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.HandleValueSearchKey(e) && sender is FrameworkElement { Tag: AddressObject address } item) {
			this.SearchAddress(address, item);
		}
	}

	/// <summary>
	/// 住所を選択し、Ctrl キーの状態に合わせて、その住所だけで検索するか、今の条件に足します。
	/// </summary>
	/// <param name="address">検索する住所ノード。</param>
	/// <param name="anchor">足す行を選ぶメニューの表示基準となる要素。</param>
	private void SearchAddress(AddressObject address, FrameworkElement anchor) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		// Ctrl+クリックでは、このあとツリーが選択を外すため、クリックの処理が終わってから選ぶ
		this.DispatcherQueue.TryEnqueue(() => vm.SelectedAddress.Value = address);
		ValueSearchHelper.Apply(anchor, null, vm.SearchConditionManagerViewModel, addTo => vm.ApplyAddressCondition(address, addTo));
	}

	/// <summary>
	/// 住所のコンテキストメニューを開く際に、検索の項目を入れます。
	/// </summary>
	/// <param name="sender">イベント発生元のメニュー。</param>
	/// <param name="e">イベント引数。</param>
	private void AddressContextMenu_Opening(object sender, object e) {
		if (sender is MenuFlyout { Target.Tag: AddressObject address } flyout && this.ViewModel is { } vm) {
			ValueSearchHelper.SetMenuItems(flyout, vm.SearchConditionManagerViewModel, addTo => vm.ApplyAddressCondition(address, addTo));
		}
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