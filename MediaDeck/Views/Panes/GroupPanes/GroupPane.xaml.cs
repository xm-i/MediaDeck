using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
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
	/// <summary>
	/// ツールバー向けのコンパクト表示にするかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(GroupPane),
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
		if (d is GroupPane control) {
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
		if (this.IsUnloadedEventStale) {
			return;
		}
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

	/// <summary>
	/// コンパクト表示のメニューを開くときに、グループ化のキー・向き・設定の項目を作り直します。
	/// </summary>
	private void CompactMenu_Opening(object sender, object e) {
		this.CompactMenu.Items.Clear();
		var vm = this.ViewModel;
		if (vm is null) {
			return;
		}
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		foreach (var option in vm.GroupOptions) {
			var item = new RadioMenuFlyoutItem {
				Text = option.DisplayName,
				GroupName = "GroupOption",
				IsChecked = ReferenceEquals(option, vm.CurrentOption.Value),
				Icon = new FontIcon { Glyph = option.IconGlyph },
			};
			item.Click += (_, _) => vm.CurrentOption.Value = option;
			this.CompactMenu.Items.Add(item);
		}
		this.CompactMenu.Items.Add(new MenuFlyoutSeparator());
		this.AddDirectionItems(vm.Direction.Value, vm.IsGroupingEnabled.Value, stringProvider, direction => vm.Direction.Value = direction);
		this.CompactMenu.Items.Add(new MenuFlyoutSeparator());
		var settings = new MenuFlyoutItem {
			Text = stringProvider.GetString("Group_OpenSettingsMenu"),
			Icon = new FontIcon { Glyph = "\uE713" },
		};
		settings.Click += this.OpenGroupSettingsWindowButton_Click;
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