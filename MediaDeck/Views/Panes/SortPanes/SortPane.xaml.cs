using System.Collections.Specialized;
using System.ComponentModel;

using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.SortPanes;
using MediaDeck.Views.Sort;

using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.SortPanes;

/// <summary>
/// ソートペインのビュー。
/// </summary>
public sealed partial class SortPane {
	private readonly CompositeDisposable _vmSubscriptions = new();
	private bool _isSyncingSelection;

	/// <summary>
	/// <see cref="SortPane"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SortPane() {
		this.InitializeComponent();
		this.Loaded += this.SortPane_Loaded;
		this.Unloaded += this.SortPane_Unloaded;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(SortSelectorViewModel? oldViewModel, SortSelectorViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel != null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void SortPane_Loaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	private void SortPane_Unloaded(object sender, RoutedEventArgs e) {
		this._vmSubscriptions.Clear();
	}

	private void SubscribeViewModel(SortSelectorViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			return;
		}
		vm.SortConditions.CollectionChanged += this.SortConditions_CollectionChanged;
		Disposable.Create(() => {
			vm.SortConditions.CollectionChanged -= this.SortConditions_CollectionChanged;
		}).AddTo(this._vmSubscriptions);
		this.SyncSelectionFromViewModel();
	}

	private void SortConditions_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		this.SyncSelectionFromViewModel();
		this.DispatcherQueue?.TryEnqueue(this.SyncSelectionFromViewModel);
	}

	private void SyncSelectionFromViewModel() {
		if (this.ViewModel is null) {
			return;
		}
		var target = this.ViewModel.CurrentCondition.Value;
		if (ReferenceEquals(this.CurrentCondition.SelectedItem, target)) {
			return;
		}
		this._isSyncingSelection = true;
		try {
			this.CurrentCondition.SelectedItem = target;
		} finally {
			this._isSyncingSelection = false;
		}
	}

	private void OpenSortSettingsWindowButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<SortManagerWindow>(this);
	}

	private void CurrentCondition_SelectionChanged(object sender, Microsoft.UI.Xaml.Controls.SelectionChangedEventArgs e) {
		if (this._isSyncingSelection) {
			return;
		}
		var selected = e.AddedItems.FirstOrDefault();
		if (selected is not SortConditionViewModel scvm) {
			return;
		}
		this.ViewModel?.CurrentCondition.Value = scvm;
	}


	private void DirectionToggleButton_Checked(object sender, RoutedEventArgs e) {
		this.ViewModel?.Direction.Value = ListSortDirection.Ascending;
	}

	private void DirectionToggleButton_Unchecked(object sender, RoutedEventArgs e) {
		this.ViewModel?.Direction.Value = ListSortDirection.Descending;
	}
}


public abstract class SortPaneUserControl : UserControlBase<SortSelectorViewModel>;