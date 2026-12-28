using System.Windows.Input;
using MediaDeck.ViewModels.Panes.DetailPanes;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// 詳細情報ペインのセレクター。
/// </summary>
public sealed partial class DetailSelector {
	/// <summary>
	/// ペインを隠すコマンドの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty HidePaneCommandProperty =
		DependencyProperty.Register(
			nameof(HidePaneCommand),
			typeof(ICommand),
			typeof(DetailSelector),
			new PropertyMetadata(null));

	/// <summary>
	/// 見出しの「隠す」ボタンで実行するコマンドを取得または設定します。
	/// </summary>
	public ICommand? HidePaneCommand {
		get {
			return (ICommand?)this.GetValue(HidePaneCommandProperty);
		}

		set {
			this.SetValue(HidePaneCommandProperty, value);
		}
	}

	private readonly SerialDisposable _viewModelDisposable = new();

	/// <summary>
	/// <see cref="DetailSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DetailSelector() {
		this.InitializeComponent();
		this.PropertiesPaneRow.MinHeight = DetailSelectorViewModel.PropertiesPaneMinHeight;
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 表示されたときに、下段のタグ領域を表示するかどうかの購読を始めます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeShowsTagsPane(this.ViewModel);
	}

	/// <summary>
	/// 表示されなくなったときに、下段のタグ領域を表示するかどうかの購読をやめます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (!this.IsUnloadedEventStale) {
			this._viewModelDisposable.Disposable = null;
		}
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(DetailSelectorViewModel? oldViewModel, DetailSelectorViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeShowsTagsPane(newViewModel);
		}
	}

	/// <summary>
	/// 下段のタグ領域を表示するかどうかを高さに反映し、以降の変更にも追従します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeShowsTagsPane(DetailSelectorViewModel? viewModel) {
		this._viewModelDisposable.Disposable = viewModel?.ShowsTagsPane.Subscribe(_ => this.UpdateTagsPaneHeightLimits());
	}

	/// <summary>
	/// 表示領域の高さが変わったときに、下段のタグ領域の高さの範囲を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void DetailContentGrid_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateTagsPaneHeightLimits();
	}

	/// <summary>
	/// 上段のプロパティ領域が最小の高さを下回らないよう、下段のタグ領域の高さの範囲を決めます。
	/// タグを表示しない設定のときは、保存した高さを変えずに上段へ場所を譲るため、範囲を 0 にします。
	/// </summary>
	private void UpdateTagsPaneHeightLimits() {
		if (this.ViewModel is { ShowsTagsPane.Value: false }) {
			this.TagsPaneRow.MinHeight = 0;
			this.TagsPaneRow.MaxHeight = 0;
			return;
		}
		this.TagsPaneRow.MinHeight = DetailSelectorViewModel.TagsPaneMinHeight;
		this.TagsPaneRow.MaxHeight = DetailSelectorViewModel.CalculateTagsPaneMaxHeight(
			this.DetailContentGrid.ActualHeight,
			this.TagsPaneSplitter.ActualHeight);
	}
}

/// <summary>
/// DetailSelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DetailSelectorUserControl : UserControlBase<DetailSelectorViewModel>;