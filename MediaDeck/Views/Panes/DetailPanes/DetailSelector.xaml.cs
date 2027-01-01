using System.Windows.Input;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.Helpers;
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

	/// <summary>
	/// 編集 Flyout 表示中にクリックを透過させる要素の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OverlayPassThroughElementProperty =
		DependencyProperty.Register(
			nameof(OverlayPassThroughElement),
			typeof(DependencyObject),
			typeof(DetailSelector),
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
	/// 詳細ペイン内の編集 Flyout が閉じたときに発生します。
	/// </summary>
	public event EventHandler<EditFlyoutClosedEventArgs>? EditFlyoutClosed;

	private readonly SerialDisposable _viewModelDisposable = new();
	private long[] _lastTargetFileIds = [];
	private bool _isTargetFilesInitialized;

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
	/// 表示されたときに、下段のタグ領域の表示状態や選択状態の購読を始めます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// 表示されなくなったときに、購読をやめ、開いている編集 Flyout を閉じます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (!this.IsUnloadedEventStale) {
			this.HideAllEditFlyouts();
			this._viewModelDisposable.Disposable = null;
		}
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(DetailSelectorViewModel? oldViewModel, DetailSelectorViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this.HideAllEditFlyouts();
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// 下段のタグ領域の表示状態・選択対象・ペイン表示状態を購読し、不要になった編集 Flyout をまとめて閉じます。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(DetailSelectorViewModel? viewModel) {
		this._isTargetFilesInitialized = false;
		this._lastTargetFileIds = [];
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			return;
		}

		var disposables = new CompositeDisposable();
		viewModel.TargetFiles.Subscribe(files => {
			var ids = files?.Select(x => x.Id).ToArray() ?? [];
			if (!this._isTargetFilesInitialized) {
				this._isTargetFilesInitialized = true;
				this._lastTargetFileIds = ids;
				return;
			}
			if (!ids.SequenceEqual(this._lastTargetFileIds)) {
				this._lastTargetFileIds = ids;
				this.HideAllEditFlyouts();
			}
		}).AddTo(disposables);
		viewModel.ShowsTagsPane.Subscribe(shows => {
			this.UpdateTagsPaneHeightLimits();
			if (!shows) {
				this.TagsDetailView.HideEditFlyout();
			}
		}).AddTo(disposables);
		viewModel.PropertiesViewModel.IsPaneVisible.Subscribe(isVisible => {
			if (!isVisible) {
				this.HideAllEditFlyouts();
			}
		}).AddTo(disposables);
		this._viewModelDisposable.Disposable = disposables;
	}

	/// <summary>
	/// 子ビューの編集 Flyout が閉じたイベントを親へ中継します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">閉じた Flyout の情報。</param>
	private void Child_EditFlyoutClosed(object? sender, EditFlyoutClosedEventArgs e) {
		this.EditFlyoutClosed?.Invoke(this, e);
	}

	/// <summary>
	/// クリック透過要素が変更されたときに x:Bind へ通知します。
	/// </summary>
	/// <param name="d">対象コントロール。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnOverlayPassThroughElementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is DetailSelector selector) {
			selector.RaisePropertyChanged(nameof(selector.OverlayPassThroughElement));
		}
	}

	/// <summary>
	/// 詳細ペイン内で開いているすべての編集 Flyout を閉じます。
	/// </summary>
	private void HideAllEditFlyouts() {
		this.PropertiesDetailView.HideEditFlyouts();
		this.TagsDetailView.HideEditFlyout();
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