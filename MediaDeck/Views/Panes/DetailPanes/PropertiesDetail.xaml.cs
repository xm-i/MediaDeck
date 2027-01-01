using System.Collections.Generic;
using MediaDeck.Composition.Constants;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// プロパティおよびメタデータ詳細表示を行うビュー。
/// </summary>
public sealed partial class PropertiesDetail {
	/// <summary>
	/// 評価が同じとみなす差の上限。多数のファイルの平均と整数の評価を取り違えないよう、小さい値にする。
	/// </summary>
	private const double RateTolerance = 1e-9;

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
	/// 表示されなくなったときに、表示する項目の変更の購読をやめます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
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
		if (this.IsLoaded) {
			this.SubscribeSections(newViewModel);
		}
	}
}

/// <summary>
/// PropertiesDetail の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class PropertiesDetailUserControl : UserControlBase<PropertiesDetailViewModel>;