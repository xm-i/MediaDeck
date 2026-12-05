using System.ComponentModel;
using MediaDeck.ViewModels.Panes.GroupPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.GroupPanes;

/// <summary>
/// グルーピング条件と並び順方向を選択するサイドペインのビュー。
/// </summary>
public sealed partial class GroupPane {
	/// <summary>
	/// <see cref="GroupPane"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupPane() {
		this.InitializeComponent();
	}

	private void GroupKeyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		var selected = e.AddedItems.FirstOrDefault();
		if (selected is not GroupOptionViewModel option) {
			return;
		}
		this.ViewModel?.CurrentOption.Value = option;
	}

	private void DirectionToggleButton_Checked(object sender, RoutedEventArgs e) {
		this.ViewModel?.Direction.Value = ListSortDirection.Ascending;
	}

	private void DirectionToggleButton_Unchecked(object sender, RoutedEventArgs e) {
		this.ViewModel?.Direction.Value = ListSortDirection.Descending;
	}
}

/// <summary>
/// <see cref="GroupPane"/> の基底クラス。<see cref="UserControlBase{T}"/> を介して <see cref="GroupSelectorViewModel"/> を提供します。
/// </summary>
public abstract class GroupPaneUserControl : UserControlBase<GroupSelectorViewModel>;