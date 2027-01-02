using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Constants;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.Controls;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// プロパティおよびメタデータ詳細表示を行うビュー。
/// </summary>
public sealed partial class PropertiesDetail {
	/// <summary>
	/// 評価が同じとみなす差の上限。多数のファイルの平均と整数の評価を取り違えないよう、小さい値にする。
	/// </summary>
	private const double RateTolerance = 1e-9;

	/// <summary>
	/// 編集 Flyout 表示中にクリックを透過させる要素の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OverlayPassThroughElementProperty =
		DependencyProperty.Register(
			nameof(OverlayPassThroughElement),
			typeof(DependencyObject),
			typeof(PropertiesDetail),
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
	/// 説明またはカスタムプロパティの編集 Flyout が閉じたときに発生します。
	/// </summary>
	public event EventHandler<EditFlyoutClosedEventArgs>? EditFlyoutClosed;

	private readonly SerialDisposable _viewModelDisposable = new();

	/// <summary>
	/// 今の並びのプロパティ欄の購読。並べ直すたびに入れ替える
	/// </summary>
	private readonly SerialDisposable _sectionsDisposable = new();

	/// <summary>
	/// 今の並びのために作った、見出しの項目を置くパネル
	/// </summary>
	private readonly List<Panel> _createdPanels = [];

	/// <summary>
	/// <see cref="PropertiesDetail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PropertiesDetail() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 表示されたときに、表示する項目の変更の購読を始めます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeSections(this.ViewModel);
	}

	/// <summary>
	/// 開いている編集 Flyout（説明・カスタムプロパティ）を閉じます。
	/// </summary>
	public void HideEditFlyouts() {
		if (this.EditDescriptionFlyout.IsOpen) {
			this.EditDescriptionFlyout.Hide();
		}
		this.CustomPropertiesBlock.HideEditFlyout();
	}

	/// <summary>
	/// 表示されなくなったときに、表示する項目の変更の購読をやめ、開いている編集 Flyout を閉じます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this.HideEditFlyouts();
		this._viewModelDisposable.Disposable = null;
		this._sectionsDisposable.Disposable = null;
	}

	/// <summary>
	/// 表示する項目の並びを画面に反映し、以降の変更にも追従します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeSections(PropertiesDetailViewModel? viewModel) {
		this._viewModelDisposable.Disposable = viewModel?.Sections.Subscribe(this.ArrangeSections);
	}

	/// <summary>
	/// 部品を、表示する項目の順に並べ直します。選ばれていない項目の部品は、どこにも置きません。
	/// </summary>
	/// <param name="sections">表示する項目のまとまり（上から表示する順）。</param>
	private void ArrangeSections(DetailPaneSectionViewModel[] sections) {
		this.HideEditFlyouts();
		var disposables = new CompositeDisposable();
		this._sectionsDisposable.Disposable = disposables;

		// 部品は 1 か所にしか置けないため、前の並びからすべて外してから置き直す
		foreach (var panel in this._createdPanels) {
			panel.Children.Clear();
		}
		this._createdPanels.Clear();
		this.LeadingPreviewHost.Child = null;
		this.LeadingHeadingPanel.Children.Clear();
		this.SectionsPanel.Children.Clear();

		var hasLeadingPreview = sections is [{ Kind: DetailPaneSectionKind.Preview }, ..];
		foreach (var (index, section) in sections.Index()) {
			switch (section.Kind) {
				case DetailPaneSectionKind.Preview when index == 0:
					this.LeadingPreviewHost.Child = this.PreviewBlock;
					break;
				case DetailPaneSectionKind.Preview:
					this.SectionsPanel.Children.Add(this.PreviewBlock);
					break;
				case DetailPaneSectionKind.Heading when index == 0 || (index == 1 && hasLeadingPreview):
					this.AddHeadingItems(this.LeadingHeadingPanel, section.Items);
					break;
				case DetailPaneSectionKind.Heading:
					var heading = new StackPanel { Spacing = this.LeadingHeadingPanel.Spacing };
					this._createdPanels.Add(heading);
					this.AddHeadingItems(heading, section.Items);
					this.SectionsPanel.Children.Add(heading);
					break;
				case DetailPaneSectionKind.Properties:
					// プロパティの欄は、間にほかの項目を挟むと複数になるため、まとまりごとにカードを作る
					var tiles = this.CreatePropertyTiles();
					var card = new Border {
						Style = (Style)Application.Current.Resources["InspectorCardStyle"],
						Child = tiles,
					};
					section.Properties
						.Subscribe(properties => {
							tiles.ItemsSource = properties;
							// 値のある項目がないときに、空のカードが残らないようにする
							card.Visibility = properties.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
						})
						.AddTo(disposables);
					this.SectionsPanel.Children.Add(card);
					break;
				case DetailPaneSectionKind.CustomProperties:
					this.SectionsPanel.Children.Add(this.CustomPropertiesBlock);
					break;
				case DetailPaneSectionKind.Metadata:
					this.SectionsPanel.Children.Add(this.MetadataBlock);
					break;
				default:
					this.SectionsPanel.Children.Add(this.DescriptionBlock);
					break;
			}
		}
	}

	/// <summary>
	/// 見出しの項目を、表示する順に置きます。
	/// </summary>
	/// <param name="panel">置く先のパネル。</param>
	/// <param name="itemIds">見出しの項目の ID（上から表示する順）。</param>
	private void AddHeadingItems(StackPanel panel, IReadOnlyList<string> itemIds) {
		foreach (var itemId in itemIds) {
			panel.Children.Add(itemId switch {
				DisplayItemIds.FileName => this.FileNameBlock,
				DisplayItemIds.Rate => this.RateBlock,
				_ => this.FilePathBlock,
			});
		}
	}

	/// <summary>
	/// 項目名と値を、ペインの幅に応じて 1〜2 列に並べる欄を作ります。
	/// </summary>
	/// <returns>プロパティを並べる欄。</returns>
	private ItemsRepeater CreatePropertyTiles() {
		return new ItemsRepeater {
			ItemTemplate = this.Resources["PropertyTemplate"],
			Layout = new AdaptiveTileLayout {
				MinColumnWidth = 96,
				MaxColumns = 2,
				ColumnSpacing = 8,
				RowSpacing = 8,
			},
			// 既定では並び全体で 1 か所にしか止まらず、ほかの項目のボタンへキーボードで移れない
			TabFocusNavigation = KeyboardNavigationMode.Local,
		};
	}

	/// <summary>
	/// 評価コントロールが操作されたときに、選択中のファイルの評価を変更します。
	/// </summary>
	private void RatingControl_ValueChanged(RatingControl sender, object args) {
		if (this.ViewModel is not { } vm) {
			return;
		}

		// 選択の切り替えで表示が変わっただけのときは保存しない
		if (Math.Abs(sender.Value - vm.Rate.Value) <= RateTolerance) {
			return;
		}

		var rate = vm.ResolveInputRate(sender.Value);
		if (Math.Abs(rate - sender.Value) > RateTolerance) {
			// コントロールは評価なしに戻っているため、保存する評価に表示を合わせる
			sender.Value = rate;
		}
		vm.UpdateRateCommand.Execute(rate);
	}

	/// <summary>
	/// 組み込みプロパティの検索ボタンが押されたときに、その値で検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchPropertyButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: FileProperty property } button && this.ViewModel is { } vm) {
			ValueSearchHelper.Apply(button, null, vm.SearchConditionManagerViewModel, addTo => vm.SearchByProperty(property, addTo));
		}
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
	/// メタデータ項目の検索ボタンが押されたときに、その値で検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchMetadataButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: MetadataDetailItem item } button && this.ViewModel is { } vm) {
			ValueSearchHelper.Apply(button, null, vm.SearchConditionManagerViewModel, addTo => vm.SearchByMetadata(item, addTo));
		}
	}

	/// <summary>
	/// 組み込みプロパティ・内訳行・メタデータ項目のコピーボタンが押されたときに、その値をコピーします。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン（<see cref="FrameworkElement.Tag"/> に項目を入れておく）。</param>
	/// <param name="e">イベント引数。</param>
	private void CopyValueButton_Click(object sender, RoutedEventArgs e) {
		switch ((sender as FrameworkElement)?.Tag) {
			case FileProperty property:
				this.ViewModel?.CopyProperty(property);
				break;
			case FilePropertyBreakdownItem item:
				this.ViewModel?.CopyBreakdownItem(item);
				break;
			case MetadataDetailItem item:
				this.ViewModel?.CopyMetadata(item);
				break;
		}
	}

	/// <summary>
	/// メタデータ項目の「全文を表示」が押されたときに、全文のダイアログを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void ShowMetadataValueButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: MetadataDetailItem item }) {
			await UiActionHelper.RunSafelyAsync(() => this.ShowMetadataValueAsync(item), "メタデータの全文の表示");
		}
	}

	/// <summary>
	/// メタデータ項目の全文のダイアログを開き、閉じるまで待ちます。
	/// </summary>
	/// <param name="item">対象のメタデータ項目。</param>
	/// <returns>ダイアログが閉じるまでのタスク。</returns>
	private async Task ShowMetadataValueAsync(MetadataDetailItem item) {
		if (this.ViewModel is not { } vm || this.XamlRoot is not { } xamlRoot) {
			return;
		}
		using var dialogViewModel = vm.CreateMetadataValueDialogViewModel(item);
		var dialog = new MetadataValueDialog(dialogViewModel, Ioc.Default.GetRequiredService<IConfigStore>()) {
			XamlRoot = xamlRoot,
		};
		await ContentDialogGuard.ShowAsync(dialog);
	}

	/// <summary>
	/// 見出しの評価・フォルダと、説明の検索ボタンが押されたときに、その値で検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン（<see cref="FrameworkElement.Tag"/> に検索のコマンドを入れておく）。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchCommandButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: ReactiveCommand<SearchConditionRowTarget?> command } button) {
			ValueSearchHelper.Apply(button, null, this.ViewModel?.SearchConditionManagerViewModel, command.Execute);
		}
	}

	/// <summary>
	/// 説明文の編集 Flyout を開く直前に、クリック透過要素を反映します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditDescriptionFlyout_Opening(object? sender, object e) {
		this.EditDescriptionFlyout.OverlayInputPassThroughElement = this.OverlayPassThroughElement;
	}

	/// <summary>
	/// 説明文の編集 Flyout が開いたときに、入力欄へフォーカスを移してキャレットを末尾に置きます。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditDescriptionFlyout_Opened(object? sender, object e) {
		this.DescriptionTextBox.SelectionStart = this.DescriptionTextBox.Text?.Length ?? 0;
		FlyoutFocusHelper.FocusElement(this.DescriptionTextBox, () => this.EditDescriptionFlyout.IsOpen);
	}

	/// <summary>
	/// 説明文の編集 Flyout が閉じる直前に、内容を保存します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="args">イベント引数。</param>
	private void EditDescriptionFlyout_Closing(FlyoutBase sender, FlyoutBaseClosingEventArgs args) {
		this.ViewModel?.CommitDescriptionEdit();
	}

	/// <summary>
	/// 説明文の編集 Flyout が閉じたときに、内容を保存し、親へ閉鎖を通知します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditDescriptionFlyout_Closed(object? sender, object e) {
		this.ViewModel?.CommitDescriptionEdit();
		this.EditFlyoutClosed?.Invoke(this, new EditFlyoutClosedEventArgs(this.EditDescriptionContent, this.EditDescriptionButton));
	}

	/// <summary>
	/// カスタムプロパティの編集 Flyout が閉じたイベントを親へ中継します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">閉じた Flyout の情報。</param>
	private void CustomPropertiesBlock_EditFlyoutClosed(object? sender, EditFlyoutClosedEventArgs e) {
		this.EditFlyoutClosed?.Invoke(this, e);
	}

	/// <summary>
	/// クリック透過要素が変更されたときに x:Bind と説明文編集 Flyout へ反映します。
	/// </summary>
	/// <param name="d">対象コントロール。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnOverlayPassThroughElementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is PropertiesDetail detail) {
			detail.EditDescriptionFlyout.OverlayInputPassThroughElement = detail.OverlayPassThroughElement;
			detail.RaisePropertyChanged(nameof(detail.OverlayPassThroughElement));
		}
	}

	/// <summary>
	/// 説明文の入力欄からフォーカスが外れたとき（または入力欄が破棄されるとき）に、内容を自動で保存します。
	/// </summary>
	private void DescriptionTextBox_LostFocus(object sender, RoutedEventArgs e) {
		// この時点で入力欄の表示が別のファイルに切り替わっていることがあるため、入力欄からは読まない
		this.ViewModel?.CommitDescriptionEdit();
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(PropertiesDetailViewModel? oldViewModel, PropertiesDetailViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		// 入力したまま別のタブへ切り替わった場合は、切り替わる前のタブのファイルに保存する
		oldViewModel?.CommitEdits();
		this.HideEditFlyouts();
		if (this.IsLoaded) {
			this.SubscribeSections(newViewModel);
		}
	}
}

/// <summary>
/// PropertiesDetail の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class PropertiesDetailUserControl : UserControlBase<PropertiesDetailViewModel>;