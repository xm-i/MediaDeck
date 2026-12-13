using System.Collections.Generic;
using System.Collections.Specialized;
using MediaDeck.ViewModels.Sort;
using MediaDeck.Views.Helpers;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Sort;

/// <summary>
/// ソート条件管理ビュー。
/// </summary>
public sealed partial class SortManagerView {
	private readonly CompositeDisposable _vmSubscriptions = new();
	private readonly CompositeDisposable _reorderDisposables = new();
	private bool _isSyncingSelection;

	/// <summary>
	/// <see cref="SortManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SortManagerView() {
		this.InitializeComponent();
		this.Loaded += this.SortManagerView_Loaded;
		this.Unloaded += this.SortManagerView_Unloaded;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(SortManagerViewModel? oldViewModel, SortManagerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel != null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void SortManagerView_Loaded(object sender, RoutedEventArgs e) {
		this._reorderDisposables.Clear();
		new ListViewReorderHelper<SortConditionEditorViewModel>(
			this.ConditionListView,
			this.ReorderInsertIndicator,
			this.ReorderInsertIndicatorTransform,
			() => this.ViewModel?.SortConditions as IList<SortConditionEditorViewModel>,
			(oldIndex, newIndex) => {
				this.ViewModel?.MoveCondition(oldIndex, newIndex);
			}).AddTo(this._reorderDisposables);

		this.SubscribeViewModel(this.ViewModel);
	}

	private void SortManagerView_Unloaded(object sender, RoutedEventArgs e) {
		this._vmSubscriptions.Clear();
		this._reorderDisposables.Clear();
	}

	private void SubscribeViewModel(SortManagerViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			return;
		}

		vm.BeforeSortConditionsChanged += this.OnBeforeSortConditionsChanged;
		vm.SortConditions.CollectionChanged += this.OnSortConditionsCollectionChanged;
		Disposable.Create(() => {
			vm.BeforeSortConditionsChanged -= this.OnBeforeSortConditionsChanged;
			vm.SortConditions.CollectionChanged -= this.OnSortConditionsCollectionChanged;
		}).AddTo(this._vmSubscriptions);

		vm.CurrentCondition
			.Subscribe(_ => {
				this.SyncSelectedConditionFromViewModel();
			})
			.AddTo(this._vmSubscriptions);

		this.SyncSelectedConditionFromViewModel();
	}

	private void OnBeforeSortConditionsChanged(NotifyCollectionChangedAction action) {
		this._isSyncingSelection = true;
	}

	private void OnSortConditionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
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
		if (target is not null && !this.ViewModel.SortConditions.Contains(target)) {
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
		if (e.AddedItems.FirstOrDefault() is SortConditionEditorViewModel selected) {
			this.ViewModel.CurrentCondition.Value = selected;
		} else if (this.ConditionListView.SelectedItem is null) {
			this.ViewModel.CurrentCondition.Value = null;
		}
	}
}

/// <summary>
/// <see cref="SortManagerView"/> の基底クラス。
/// </summary>
public class SortManagerViewUserControl : UserControlBase<SortManagerViewModel>;