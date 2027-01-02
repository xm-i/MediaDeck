using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using MediaDeck.Core.Primitives;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.CustomProperties;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// 詳細ペインの、カスタムプロパティの読み取り専用表示と Flyout 編集を行うビュー。
/// </summary>
public sealed partial class CustomPropertiesDetail {
	/// <summary>
	/// 編集 Flyout 表示中にクリックを透過させる要素の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OverlayPassThroughElementProperty =
		DependencyProperty.Register(
			nameof(OverlayPassThroughElement),
			typeof(DependencyObject),
			typeof(CustomPropertiesDetail),
			new PropertyMetadata(null, OnOverlayPassThroughElementChanged));

	/// <summary>
	/// 編集 Flyout 表示中にクリックを透過させる要素を取得または設定します。
	/// </summary>
	public DependencyObject? OverlayPassThroughElement {
		get {
			return (DependencyObject?)this.GetValue(OverlayPassThroughElementProperty);
		}

		set {
			this.SetValue(OverlayPassThroughElementProperty, value);
		}
	}

	/// <summary>
	/// カスタムプロパティ編集 Flyout が閉じたときに発生します。
	/// </summary>
	public event EventHandler<EditFlyoutClosedEventArgs>? EditFlyoutClosed;

	private readonly CompositeDisposable _vmSubscriptions = new();
	private bool _isForceClosing;
	private bool _isOpeningManager;

	/// <summary>
	/// <see cref="CustomPropertiesDetail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertiesDetail() {
		this.InitializeComponent();
		this.Loaded += (_, _) => this.SubscribeViewModel(this.ViewModel);
		this.Unloaded += (_, _) => {
			if (this.IsUnloadedEventStale) {
				return;
			}
			this.HideEditFlyout();
			this._vmSubscriptions.Clear();
		};
	}

	/// <summary>
	/// 開いているカスタムプロパティ編集 Flyout を強制的に閉じます。
	/// </summary>
	public void HideEditFlyout() {
		if (!this.EditCustomPropertiesFlyout.IsOpen) {
			return;
		}
		this._isForceClosing = true;
		try {
			this.EditCustomPropertiesFlyout.Hide();
		} finally {
			this._isForceClosing = false;
		}
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(CustomPropertiesDetailViewModel? oldViewModel, CustomPropertiesDetailViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		oldViewModel?.CommitEdits();
		this.HideEditFlyout();
		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel is not null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// ViewModel の表示状態・入力エラー状態を購読します。
	/// </summary>
	/// <param name="vm">購読対象の ViewModel。</param>
	private void SubscribeViewModel(CustomPropertiesDetailViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			this.UpdateOverlayPassThroughElement();
			return;
		}
		vm.IsVisible
			.Where(x => !x)
			.Subscribe(_ => this.HideEditFlyout())
			.AddTo(this._vmSubscriptions);
		vm.HasInvalidInput
			.Subscribe(_ => this.UpdateOverlayPassThroughElement())
			.AddTo(this._vmSubscriptions);
	}

	/// <summary>
	/// クリック透過要素を同期します。不正な数値入力がある間は、外クリックが一覧へ貫通して入力が消えるのを防ぐため無効にします。
	/// </summary>
	private void UpdateOverlayPassThroughElement() {
		this.EditCustomPropertiesFlyout.OverlayInputPassThroughElement = this.ViewModel is { HasInvalidInput.Value: true }
			? null
			: this.OverlayPassThroughElement;
	}

	/// <summary>
	/// クリック透過要素が変更されたときに編集 Flyout へ反映します。
	/// </summary>
	/// <param name="d">対象コントロール。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnOverlayPassThroughElementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is CustomPropertiesDetail detail) {
			detail.UpdateOverlayPassThroughElement();
		}
	}

	/// <summary>
	/// 編集中項目と追加候補の両方があるときだけ区切り線を表示します（x:Bind 用）。
	/// </summary>
	/// <param name="hasItems">編集中項目があるかどうか。</param>
	/// <param name="hasCandidates">追加候補があるかどうか。</param>
	/// <returns>区切り線の表示状態。</returns>
	private Visibility ShowCandidatesSeparator(bool hasItems, bool hasCandidates) {
		return hasItems && hasCandidates ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 編集 Flyout を開く直前に、クリック透過要素を最新の入力状態に合わせて反映します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditCustomPropertiesFlyout_Opening(object? sender, object e) {
		this.UpdateOverlayPassThroughElement();
	}

	/// <summary>
	/// 編集 Flyout が開いたときに、最初の入力欄または操作可能な要素へフォーカスを移します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditCustomPropertiesFlyout_Opened(object? sender, object e) {
		this.DispatcherQueue?.TryEnqueue(() => {
			if (!this.EditCustomPropertiesFlyout.IsOpen) {
				return;
			}
			var target = (this.EditPropertiesItemsControl.Visibility == Visibility.Visible
					? FocusManager.FindFirstFocusableElement(this.EditPropertiesItemsControl) as Control
					: null)
				?? FocusManager.FindFirstFocusableElement(this.EditCustomPropertiesContent) as Control;
			FlyoutFocusHelper.FocusElement(target, () => this.EditCustomPropertiesFlyout.IsOpen);
		});
	}

	/// <summary>
	/// 編集 Flyout が閉じる直前に未保存の入力内容を確定します。保存できない入力エラーがある間は閉じません。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="args">イベント引数。</param>
	private void EditCustomPropertiesFlyout_Closing(FlyoutBase sender, FlyoutBaseClosingEventArgs args) {
		this.ViewModel?.CommitEdits();
		if (!this._isForceClosing && this.ViewModel is { HasInputError.Value: true }) {
			args.Cancel = true;
			this.FocusFirstErrorInput();
		}
	}

	/// <summary>
	/// 編集 Flyout が閉じたときに、未保存入力を確定し、親へ閉鎖を通知します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditCustomPropertiesFlyout_Closed(object? sender, object e) {
		this.ViewModel?.CommitEdits();
		if (!this._isOpeningManager) {
			this.EditFlyoutClosed?.Invoke(this, new EditFlyoutClosedEventArgs(this.EditCustomPropertiesContent, this.EditCustomPropertiesButton));
		}
	}

	/// <summary>
	/// 最初の入力エラー項目へフォーカスを移し、見える位置までスクロールします。
	/// </summary>
	private void FocusFirstErrorInput() {
		var target = this.EditPropertiesItemsControl
			.FindDescendants()
			.OfType<TextBox>()
			.FirstOrDefault(x => x.Tag is CustomPropertyDetailItemViewModel { HasInputError.Value: true });
		if (target is null) {
			return;
		}
		target.Focus(FocusState.Programmatic);
		target.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
	}

	/// <summary>
	/// 追加したプロパティにすぐ値を入れられるよう、入力欄にフォーカスを移します。
	/// </summary>
	/// <param name="sender">表示された入力欄のパネル</param>
	/// <param name="e">イベント引数</param>
	private void InputPanel_Loaded(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel { IsNew: true } item } panel) {
			item.IsNew = false;
			(FocusManager.FindFirstFocusableElement(panel) as Control)?.Focus(FocusState.Programmatic);
			// フォーカスを移しただけでは、入力欄が端の影に隠れる位置で止まることがある
			panel.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
		}
	}

	/// <summary>
	/// Enter を押したときに、入力欄を離れなくても保存します。
	/// </summary>
	/// <param name="sender">キーが押された入力欄</param>
	/// <param name="e">イベント引数</param>
	private void ValueTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.IsPlainEnter(e) && sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel item }) {
			e.Handled = true;
			item.Commit();
		}
	}

	/// <summary>
	/// 入力欄からフォーカスが外れたとき（または入力欄が破棄されるとき）に保存します。
	/// </summary>
	/// <param name="sender">入力欄</param>
	/// <param name="e">イベント引数</param>
	private void ValueTextBox_LostFocus(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel item }) {
			item.Commit();
		}
	}

	/// <summary>
	/// 未追加プロパティの候補ボタンが押されたときに、そのプロパティの入力欄を追加します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void AddCandidateButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyCandidate candidate }) {
			this.ViewModel?.AddProperty(candidate.Id);
		}
	}

	/// <summary>
	/// 「新しいプロパティを作る...」ボタンが押されたときに、Flyout を閉じて管理画面を開きます。
	/// 保存できない入力エラーがある間は、入力が消えないように閉じず、エラーの項目へフォーカスを移します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void CreateNewPropertyButton_Click(object sender, RoutedEventArgs e) {
		this.ViewModel?.CommitEdits();
		if (this.ViewModel is { HasInputError.Value: true }) {
			this.FocusFirstErrorInput();
			return;
		}
		this._isOpeningManager = true;
		try {
			this.HideEditFlyout();
		} finally {
			this._isOpeningManager = false;
		}
		this.CreateNewProperty();
	}

	/// <summary>
	/// 検索ボタンが押されたときに、選択中のファイルに共通する値で検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel item } button) {
			ValueSearchHelper.Apply(button, null, this.ViewModel?.SearchConditionManagerViewModel, item.SearchCommand.Execute);
		}
	}

	/// <summary>
	/// 値のチップがダブルタップされたときに、その値で検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// チップ内のボタン（×）上の操作は無視します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void Chip_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is not FrameworkElement { Tag: CustomPropertyChipViewModel chip } root) {
			return;
		}
		if (IsFromChildButton(e.OriginalSource as DependencyObject, root)) {
			return;
		}
		ValueSearchHelper.Apply(root, e.GetPosition, this.ViewModel?.SearchConditionManagerViewModel, chip.SearchCommand.Execute);
	}

	/// <summary>
	/// 値のチップにフォーカスがあるときの Enter キーと Ctrl+Enter キーで、ダブルタップと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void Chip_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.HandleValueSearchKey(e) && sender is FrameworkElement { Tag: CustomPropertyChipViewModel chip } root) {
			ValueSearchHelper.Apply(root, null, this.ViewModel?.SearchConditionManagerViewModel, chip.SearchCommand.Execute);
		}
	}

	/// <summary>
	/// 値のチップ上でコンテキストメニューが要求されたときに、検索の項目を入れて、アタッチされたメニューを表示します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="args">イベント引数。</param>
	private void Chip_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (sender is not FrameworkElement { Tag: CustomPropertyChipViewModel chip } element || FlyoutBase.GetAttachedFlyout(element) is not MenuFlyout flyout) {
			return;
		}
		ValueSearchHelper.SetMenuItems(flyout, this.ViewModel?.SearchConditionManagerViewModel, chip.SearchCommand.Execute);

		if (args.TryGetPosition(element, out var point)) {
			flyout.ShowAt(element, new FlyoutShowOptions { Position = point });
		} else {
			flyout.ShowAt(element);
		}

		args.Handled = true;
	}

	/// <summary>
	/// 複数選択時の内訳行の検索ボタンが押されたときに、その値で検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchBreakdownButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: FilePropertyBreakdownItem item } button && this.ViewModel is { } vm) {
			ValueSearchHelper.Apply(button, null, vm.SearchConditionManagerViewModel, addTo => vm.SearchByBreakdownItem(item, addTo));
		}
	}

	/// <summary>
	/// コンテキストメニューから「値をコピー」が選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void CopyChipMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyChipViewModel chip }) {
			chip.CopyCommand.Execute(R3.Unit.Default);
		}
	}

	/// <summary>
	/// コンテキストメニューから「値を外す」が選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void RemoveChipMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyChipViewModel chip }) {
			chip.RemoveCommand.Execute(R3.Unit.Default);
		}
	}

	/// <summary>
	/// 発生元の要素から指定した親要素までの間にボタンがあるかどうかを判定します。
	/// </summary>
	/// <param name="source">イベントの発生元。</param>
	/// <param name="stopAt">探索を止める親要素。</param>
	/// <returns>ボタン内の操作であれば <see langword="true"/>。</returns>
	private static bool IsFromChildButton(DependencyObject? source, DependencyObject stopAt) {
		var current = source;
		while (current is not null && !ReferenceEquals(current, stopAt)) {
			if (current is ButtonBase) {
				return true;
			}
			current = VisualTreeHelper.GetParent(current);
		}
		return false;
	}

	/// <summary>
	/// カスタムプロパティ管理画面を開き、新しいプロパティを追加します。
	/// </summary>
	private void CreateNewProperty() {
		Ioc.Default.GetRequiredService<IWindowService>()
			.ActivateCentered<CustomPropertyManagerWindow>(this, window => window.ViewModel.AddCommand.Execute(R3.Unit.Default));
	}
}

/// <summary>
/// <see cref="CustomPropertiesDetail"/> の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class CustomPropertiesDetailUserControl : UserControlBase<CustomPropertiesDetailViewModel>;