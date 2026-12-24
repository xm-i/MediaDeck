using System.Collections.Specialized;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.Views.Filters;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.FilterPanes;

public sealed partial class FilterSelector {
	/// <summary>
	/// ツールバー向けのコンパクト表示にするかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(FilterSelector),
			new PropertyMetadata(false, OnIsCompactChanged));

	/// <summary>
	/// フライアウト内に置いたときの一覧の幅。
	/// </summary>
	private const double CompactListWidth = 280;

	/// <summary>
	/// フライアウト内に置いたときの一覧の最大の高さ。
	/// </summary>
	private const double CompactListMaxHeight = 420;

	private bool _isSyncingSelection;
	private readonly CompositeDisposable _vmSubscriptions = new();

	/// <summary>
	/// ツールバー向けのコンパクト表示（ボタンから一覧を開き、適用中をチップで表示）にするかどうかを取得または設定します。
	/// </summary>
	public bool IsCompact {
		get {
			return (bool)this.GetValue(IsCompactProperty);
		}

		set {
			this.SetValue(IsCompactProperty, value);
		}
	}

	public FilterSelector() {
		this.InitializeComponent();
		this.ApplyListPlacement();
		this.Loaded += this.FilterSelector_Loaded;
		this.Unloaded += (_, _) => {
			if (this.IsUnloadedEventStale) {
				return;
			}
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

	private static void OnIsCompactChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is FilterSelector control) {
			control.ApplyListPlacement();
			control.RaisePropertyChanged(nameof(control.IsCompact));
		}
	}

	/// <summary>
	/// 表示モードに合わせて、フィルター一覧を左ペインの面またはフライアウトのどちらかに置きます。
	/// </summary>
	private void ApplyListPlacement() {
		if (this.IsCompact) {
			if (ReferenceEquals(this.StandardListHost.Child, this.FilterListContent)) {
				this.StandardListHost.Child = null;
			}
			this.FilterListContent.Width = CompactListWidth;
			this.FilterListContent.MaxHeight = CompactListMaxHeight;
			this.CompactFilterFlyout.Content = this.FilterListContent;
		} else {
			if (ReferenceEquals(this.CompactFilterFlyout.Content, this.FilterListContent)) {
				this.CompactFilterFlyout.Content = null;
			}
			this.FilterListContent.Width = double.NaN;
			this.FilterListContent.MaxHeight = double.PositiveInfinity;
			this.StandardListHost.Child = this.FilterListContent;
		}
	}

	/// <summary>
	/// フライアウトを開いたときに、一覧の選択状態を ViewModel に合わせます。
	/// </summary>
	private void CompactFilterFlyout_Opened(object sender, object e) {
		this.SyncListSelectionFromViewModel(this.ViewModel?.SelectedConditions.Value);
	}

	/// <summary>
	/// 左ペイン表示（コンパクトでない）のときだけ表示する要素の表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>表示状態。</returns>
	private Visibility ToStandardVisibility(bool isCompact) {
		return isCompact ? Visibility.Collapsed : Visibility.Visible;
	}

	/// <summary>
	/// コンパクト表示のときだけ表示する要素の表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>表示状態。</returns>
	private Visibility ToCompactVisibility(bool isCompact) {
		return isCompact ? Visibility.Visible : Visibility.Collapsed;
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