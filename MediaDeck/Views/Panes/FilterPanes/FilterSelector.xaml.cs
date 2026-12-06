using System.Collections.Specialized;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.Views.Filters;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.FilterPanes;

public sealed partial class FilterSelector {
	private bool _isSyncingSelection;
	private readonly CompositeDisposable _vmSubscriptions = new();

	public FilterSelector() {
		this.InitializeComponent();
		this.Loaded += this.FilterSelector_Loaded;
		this.Unloaded += (_, _) => {
			this._vmSubscriptions.Clear();
		};
	}

	private void FilterSelector_Loaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// ViewModel の選択状態同期および購読を開始します。
	/// </summary>
	/// <param name="vm">購読対象の ViewModel。</param>
	private void SubscribeViewModel(FilterSelectorViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm == null) {
			return;
		}
		vm.UIReadyCommand.Execute(Unit.Default);
		vm.BeforeFilteringConditionsChanged += this.OnBeforeFilteringConditionsChanged;
		vm.FilteringConditions.CollectionChanged += this.OnFilteringConditionsCollectionChanged;
		Disposable.Create(() => {
			vm.BeforeFilteringConditionsChanged -= this.OnBeforeFilteringConditionsChanged;
			vm.FilteringConditions.CollectionChanged -= this.OnFilteringConditionsCollectionChanged;
		}).AddTo(this._vmSubscriptions);
		this.SyncListSelectionFromViewModel(vm.SelectedConditions.Value);
		vm.SelectedConditions
			.Subscribe(this.SyncListSelectionFromViewModel)
			.AddTo(this._vmSubscriptions);
	}

	private void OnBeforeFilteringConditionsChanged(NotifyCollectionChangedAction action) {
		this._isSyncingSelection = true;
	}

	private void OnFilteringConditionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		try {
			this.SyncListSelectionFromViewModel(this.ViewModel?.SelectedConditions.Value);
		} finally {
			this._isSyncingSelection = false;
		}
		this.DispatcherQueue?.TryEnqueue(() => {
			if (this.ViewModel is not null) {
				this.SyncListSelectionFromViewModel(this.ViewModel.SelectedConditions.Value);
			}
		});
	}

	private void SyncListSelectionFromViewModel(FilteringConditionViewModel[]? selected) {
		var selectedArray = selected ?? [];
		this._isSyncingSelection = true;
		try {
			this.FilteringConditionListBox.SelectedItems.Clear();
			foreach (var item in selectedArray) {
				if (this.ViewModel?.FilteringConditions.Contains(item) == true) {
					this.FilteringConditionListBox.SelectedItems.Add(item);
				}
			}
		} finally {
			this._isSyncingSelection = false;
		}
	}

	private void FilteringConditionListBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this._isSyncingSelection) {
			return;
		}
		if (this.ViewModel == null) {
			return;
		}
		if (sender is not ListView listView) {
			return;
		}
		var selected = listView.SelectedItems.OfType<FilteringConditionViewModel>().ToArray();
		this.ViewModel.ChangeFilteringConditionSelectionCommand.Execute(selected);
	}

	private void OpenFilterSettingsWindowButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<FilterManagerWindow>(this);
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(FilterSelectorViewModel? oldViewModel, FilterSelectorViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel != null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void FilteringConditionListBox_ItemClick(object sender, ItemClickEventArgs e) {
		if (this._isSyncingSelection) {
			return;
		}
		if (this.ViewModel == null) {
			return;
		}
		if (sender is not ListView listView) {
			return;
		}
		var selected = listView.SelectedItems.OfType<FilteringConditionViewModel>().ToArray();
		this.ViewModel.ChangeFilteringConditionSelectionCommand.Execute(selected);
	}
}


public abstract class FilterSelectorUserControl : UserControlBase<FilterSelectorViewModel>;