using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.GroupPanes;
using MediaDeck.Views.Group;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.GroupPanes;

/// <summary>
/// グルーピング条件と並び順方向を選択するサイドペインのビュー。
/// </summary>
public sealed partial class GroupPane {
	private readonly CompositeDisposable _vmSubscriptions = new();
	private bool _isSyncingSelection;

	/// <summary>
	/// <see cref="GroupPane"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupPane() {
		this.InitializeComponent();
		this.Loaded += this.GroupPane_Loaded;
		this.Unloaded += this.GroupPane_Unloaded;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(GroupSelectorViewModel? oldViewModel, GroupSelectorViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel != null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void GroupPane_Loaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	private void GroupPane_Unloaded(object sender, RoutedEventArgs e) {
		this._vmSubscriptions.Clear();
	}

	private void SubscribeViewModel(GroupSelectorViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			return;
		}
		vm.GroupOptions.CollectionChanged += this.GroupOptions_CollectionChanged;
		Disposable.Create(() => {
			vm.GroupOptions.CollectionChanged -= this.GroupOptions_CollectionChanged;
		}).AddTo(this._vmSubscriptions);
		this.SyncSelectionFromViewModel();
	}

	private void GroupOptions_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		this.SyncSelectionFromViewModel();
		this.DispatcherQueue?.TryEnqueue(this.SyncSelectionFromViewModel);
	}

	private void SyncSelectionFromViewModel() {
		if (this.ViewModel is null) {
			return;
		}
		var target = this.ViewModel.CurrentOption.Value;
		if (ReferenceEquals(this.GroupKeyComboBox.SelectedItem, target)) {
			return;
		}
		this._isSyncingSelection = true;
		try {
			this.GroupKeyComboBox.SelectedItem = target;
		} finally {
			this._isSyncingSelection = false;
		}
	}

	private void OpenGroupSettingsWindowButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<GroupManagerWindow>(this);
	}

	private void GroupKeyComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this._isSyncingSelection) {
			return;
		}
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