using System.Collections.Generic;
using MediaDeck.ViewModels.Group;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Group;

/// <summary>
/// グループ化項目の表示順を管理するビュー。
/// </summary>
public sealed partial class GroupManagerView {
	private readonly CompositeDisposable _reorderDisposables = new();

	/// <summary>
	/// <see cref="GroupManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupManagerView() {
		this.InitializeComponent();
		this.Loaded += this.GroupManagerView_Loaded;
		this.Unloaded += this.GroupManagerView_Unloaded;
	}

	private void GroupManagerView_Loaded(object sender, RoutedEventArgs e) {
		this._reorderDisposables.Clear();
		new ListViewReorderHelper<GroupItemOrderViewModel>(
			this.GroupItemListView,
			this.ReorderInsertIndicator,
			this.ReorderInsertIndicatorTransform,
			() => this.ViewModel?.GroupItems as IList<GroupItemOrderViewModel>,
			(oldIndex, newIndex) => {
				this.ViewModel?.MoveItem(oldIndex, newIndex);
			}).AddTo(this._reorderDisposables);
	}

	private void GroupManagerView_Unloaded(object sender, RoutedEventArgs e) {
		this._reorderDisposables.Clear();
	}
}

/// <summary>
/// <see cref="GroupManagerView"/> の基底クラス。
/// </summary>
public class GroupManagerViewUserControl : UserControlBase<GroupManagerViewModel>;