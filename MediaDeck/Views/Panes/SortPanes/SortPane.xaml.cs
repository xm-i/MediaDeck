using System.Collections.Specialized;
using System.ComponentModel;

using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Composition.Interfaces;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.SortPanes;
using MediaDeck.Views.Sort;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.SortPanes;

/// <summary>
/// ソートペインのビュー。
/// </summary>
public sealed partial class SortPane {
	/// <summary>
	/// ツールバー向けのコンパクト表示にするかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(SortPane),
			new PropertyMetadata(false, OnIsCompactChanged));

	/// <summary>
	/// ツールバー向けのコンパクト表示（見出しなし・横並び）にするかどうかを取得または設定します。
	/// </summary>
	public bool IsCompact {
		get {
			return (bool)this.GetValue(IsCompactProperty);
		}

		set {
			this.SetValue(IsCompactProperty, value);
		}
	}

	private static void OnIsCompactChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is SortPane control) {
			control.RaisePropertyChanged(nameof(control.IsCompact));
		}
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
		if (this.IsUnloadedEventStale) {
			return;
		}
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

	/// <summary>
	/// コンパクト表示のメニューを開くときに、並べ替え条件・向き・設定の項目を作り直します。
	/// </summary>
	private void CompactMenu_Opening(object sender, object e) {
		this.CompactMenu.Items.Clear();
		var vm = this.ViewModel;
		if (vm is null) {
			return;
		}
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		foreach (var condition in vm.SortConditions) {
			var name = condition.DisplayName.Value;
			var item = new RadioMenuFlyoutItem {
				Text = string.IsNullOrEmpty(name) ? stringProvider.GetString("SortManager_Untitled") : name,
				GroupName = "SortCondition",
				IsChecked = ReferenceEquals(condition, vm.CurrentCondition.Value),
			};
			ToolTipService.SetToolTip(item, condition.SummaryText.Value);
			item.Click += (_, _) => vm.CurrentCondition.Value = condition;
			this.CompactMenu.Items.Add(item);
		}
		this.CompactMenu.Items.Add(new MenuFlyoutSeparator());
		this.AddDirectionItems(vm.Direction.Value, true, stringProvider, direction => vm.Direction.Value = direction);
		this.CompactMenu.Items.Add(new MenuFlyoutSeparator());
		var settings = new MenuFlyoutItem {
			Text = stringProvider.GetString("Sort_OpenSettingsMenu"),
			Icon = new FontIcon { Glyph = "\uE713" },
		};
		settings.Click += this.OpenSortSettingsWindowButton_Click;
		this.CompactMenu.Items.Add(settings);
	}

	/// <summary>
	/// メニューに並び順の向き（昇順・降順）の項目を追加します。
	/// </summary>
	/// <param name="current">現在の向き。</param>
	/// <param name="isEnabled">項目を有効にするかどうか。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="apply">選んだ向きを反映する処理。</param>
	private void AddDirectionItems(ListSortDirection current, bool isEnabled, IStringProvider stringProvider, Action<ListSortDirection> apply) {
		foreach (var (direction, key, glyph) in new[] {
			(ListSortDirection.Ascending, "Sort_Direction_Ascending", "\uF0AD"),
			(ListSortDirection.Descending, "Sort_Direction_Descending", "\uF0AE"),
		}) {
			var item = new RadioMenuFlyoutItem {
				Text = stringProvider.GetString(key),
				GroupName = "Direction",
				IsChecked = current == direction,
				IsEnabled = isEnabled,
				Icon = new FontIcon { Glyph = glyph },
			};
			item.Click += (_, _) => apply(direction);
			this.CompactMenu.Items.Add(item);
		}
	}

	private void CurrentCondition_SelectionChanged(object sender, SelectionChangedEventArgs e) {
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