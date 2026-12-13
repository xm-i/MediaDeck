using System.Collections.Generic;
using System.Collections.Specialized;
using MediaDeck.ViewModels.Filters;
using MediaDeck.ViewModels.Filters.FilterItemCreators;
using MediaDeck.Views.Helpers;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace MediaDeck.Views.Filters;

/// <summary>
/// フィルター条件管理ビュー。
/// </summary>
public sealed partial class FilterManagerView {
	private readonly CompositeDisposable _vmSubscriptions = new();
	private readonly CompositeDisposable _reorderDisposables = new();
	private bool _isSyncingSelection;

	/// <summary>
	/// <see cref="FilterManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FilterManagerView() {
		this.InitializeComponent();
		this.Loaded += this.FilterManagerView_Loaded;
		this.Unloaded += this.FilterManagerView_Unloaded;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(FilterManagerViewModel? oldViewModel, FilterManagerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel != null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void FilterManagerView_Loaded(object sender, RoutedEventArgs e) {
		this._reorderDisposables.Clear();
		new ListViewReorderHelper<FilteringConditionEditorViewModel>(
			this.ConditionListView,
			this.ReorderInsertIndicator,
			this.ReorderInsertIndicatorTransform,
			() => this.ViewModel?.FilteringConditions as IList<FilteringConditionEditorViewModel>,
			(oldIndex, newIndex) => {
				this.ViewModel?.MoveCondition(oldIndex, newIndex);
			}).AddTo(this._reorderDisposables);

		this.SubscribeViewModel(this.ViewModel);
	}

	private void FilterManagerView_Unloaded(object sender, RoutedEventArgs e) {
		this._vmSubscriptions.Clear();
		this._reorderDisposables.Clear();
	}

	private void SubscribeViewModel(FilterManagerViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			return;
		}

		vm.BeforeFilteringConditionsChanged += this.OnBeforeFilteringConditionsChanged;
		vm.FilteringConditions.CollectionChanged += this.OnFilteringConditionsCollectionChanged;
		Disposable.Create(() => {
			vm.BeforeFilteringConditionsChanged -= this.OnBeforeFilteringConditionsChanged;
			vm.FilteringConditions.CollectionChanged -= this.OnFilteringConditionsCollectionChanged;
		}).AddTo(this._vmSubscriptions);

		vm.CurrentCondition
			.Subscribe(_ => {
				this.SyncSelectedConditionFromViewModel();
			})
			.AddTo(this._vmSubscriptions);

		this.SyncSelectedConditionFromViewModel();
	}

	private void OnBeforeFilteringConditionsChanged(NotifyCollectionChangedAction action) {
		this._isSyncingSelection = true;
	}

	private void OnFilteringConditionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		try {
			this.SyncSelectedConditionFromViewModel();
		} finally {
			this._isSyncingSelection = false;
		}
		this.DispatcherQueue?.TryEnqueue(() => {
			this.SyncSelectedConditionFromViewModel();
		});
	}

	private void SyncSelectedConditionFromViewModel() {
		if (this.ViewModel is null) {
			return;
		}
		var target = this.ViewModel.CurrentCondition.Value;
		if (target is not null && !this.ViewModel.FilteringConditions.Contains(target)) {
			return;
		}
		if (ReferenceEquals(this.ConditionListView.SelectedItem, target)) {
			return;
		}
		this._isSyncingSelection = true;
		try {
			this.ConditionListView.SelectedItem = target;
		} finally {
			this._isSyncingSelection = false;
		}
	}

	private void ConditionListView_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this._isSyncingSelection || this.ViewModel is null) {
			return;
		}
		if (e.AddedItems.FirstOrDefault() is FilteringConditionEditorViewModel selected) {
			this.ViewModel.CurrentCondition.Value = selected;
		} else if (this.ConditionListView.SelectedItem is null) {
			this.ViewModel.CurrentCondition.Value = null;
		}
	}

	private void FilterCreatorChip_Click(object sender, RoutedEventArgs e) {
		if (sender is ToggleButton button && button.Tag is IFilterCreatorViewModel creator) {
			this.ViewModel?.SelectFilterCreatorCommand.Execute(creator);
			// 選択中チップを再クリックしても未選択状態へ戻らないよう選択状態を維持する
			button.IsChecked = creator.IsSelected.Value;
		}
	}
}

/// <summary>
/// <see cref="FilterManagerView"/> の基底クラス。
/// </summary>
public class FilterManagerViewUserControl : UserControlBase<FilterManagerViewModel>;