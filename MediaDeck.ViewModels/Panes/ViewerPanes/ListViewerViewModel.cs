using System.Collections.ObjectModel;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.ImageComparison;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムをリスト形式（詳細表形式）で表示するビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ListViewerViewModel : ViewerPaneViewModelBase {
	/// <summary>
	/// 列ID定数。 View 側の DataTemplate キーと対応させる。
	/// </summary>
	public static class ColumnIds {
		/// <summary>サムネイル列 ID。</summary>
		public const string Thumbnail = MediaDeck.Composition.Constants.ListViewerColumnIds.Thumbnail;

		/// <summary>ファイル名列 ID。</summary>
		public const string FileName = MediaDeck.Composition.Constants.ListViewerColumnIds.FileName;

		/// <summary>解像度列 ID。</summary>
		public const string Resolution = MediaDeck.Composition.Constants.ListViewerColumnIds.Resolution;

		/// <summary>ファイルサイズ列 ID。</summary>
		public const string FileSize = MediaDeck.Composition.Constants.ListViewerColumnIds.FileSize;

		/// <summary>作成日時列 ID。</summary>
		public const string CreationTime = MediaDeck.Composition.Constants.ListViewerColumnIds.CreationTime;

		/// <summary>評価列 ID。</summary>
		public const string Rate = MediaDeck.Composition.Constants.ListViewerColumnIds.Rate;
	}

	/// <summary>
	/// 行の高さの最小値（px）。
	/// </summary>
	public const double MinRowHeight = 32;

	/// <summary>
	/// 行の高さの最大値（px）。
	/// </summary>
	public const double MaxRowHeight = 128;

	/// <summary>
	/// 評価列の最小幅（px）。星 5 つ（文字サイズ 14 で 14px × 5）と左右の余白（8px × 2）が収まる幅にし、
	/// 星 4 つと 5 つが途中で切れて同じ見た目になるのを防ぎます。これより狭い保存済みの幅も、この幅まで広げて表示します。
	/// </summary>
	public const double MinRateColumnWidth = 88;

	/// <summary>
	/// <see cref="ListViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filesManager">ファイル管理モデル</param>
	/// <param name="mediaContentLibraryViewModel">メディアコンテンツライブラリViewModel</param>
	/// <param name="searchConditionManagerViewModel">検索条件管理ViewModel</param>
	/// <param name="tabState">タブ状態モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="executionConfig">外部実行設定モデル</param>
	/// <param name="uiConfig">UI 設定モデル</param>
	/// <param name="clipboardService">クリップボード操作サービス</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス</param>
	/// <param name="internalViewerLauncher">内部ビューアを開くための窓口</param>
	/// <param name="fileReanalyzer">ファイルを再解析するサービス</param>
	/// <param name="rateShortcut">数字キーで評価を付ける操作のViewModel</param>
	/// <param name="comparison">画像を並べて比較する画面のViewModel</param>
	public ListViewerViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		IStringProvider stringProvider,
		ExecutionConfigModel executionConfig,
		UiConfigModel uiConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		FileReanalyzer fileReanalyzer,
		RateShortcutViewModel rateShortcut,
		ImageComparisonViewModel comparison)
		: base(ViewerType.List, "List", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, uiConfig, clipboardService, fileRecycler, internalViewerLauncher, fileReanalyzer, rateShortcut, comparison) {
		var viewerState = tabState.ViewerState;

		ListViewerColumn CreateBoundColumn(string columnId, string header, double defaultWidth, double minWidth, bool defaultVisible = true) {
			var colState = viewerState.GetOrCreateColumnState(columnId, defaultWidth, defaultVisible);
			var column = new ListViewerColumn(columnId, header, colState.Width.Value, minWidth: minWidth, isVisible: colState.IsVisible.Value);

			column.Width
				.Skip(1)
				.Subscribe(x => colState.Width.Value = x)
				.AddTo(this.CompositeDisposable);
			column.IsVisible
				.Skip(1)
				.Subscribe(x => colState.IsVisible.Value = x)
				.AddTo(this.CompositeDisposable);

			return column;
		}

		this.ThumbnailColumn = new ListViewerColumn(ColumnIds.Thumbnail, "", 60, minWidth: 20, canHide: false).AddTo(this.CompositeDisposable);
		this.FileNameColumn = CreateBoundColumn(ColumnIds.FileName, stringProvider.GetString("Viewer_ColumnFileName.Text"), 400, minWidth: 120).AddTo(this.CompositeDisposable);
		this.ResolutionColumn = CreateBoundColumn(ColumnIds.Resolution, stringProvider.GetString("Viewer_ColumnResolution.Text"), 100, minWidth: 60).AddTo(this.CompositeDisposable);
		this.FileSizeColumn = CreateBoundColumn(ColumnIds.FileSize, stringProvider.GetString("Viewer_ColumnSize.Text"), 100, minWidth: 60).AddTo(this.CompositeDisposable);
		this.CreationTimeColumn = CreateBoundColumn(ColumnIds.CreationTime, stringProvider.GetString("Viewer_ColumnCreationTime.Text"), 150, minWidth: 80).AddTo(this.CompositeDisposable);
		this.RateColumn = CreateBoundColumn(ColumnIds.Rate, stringProvider.GetString("Viewer_ColumnRate.Text"), 100, minWidth: MinRateColumnWidth).AddTo(this.CompositeDisposable);

		this.RowHeight = new BindableReactiveProperty<double>(ToRowHeight(this.ItemSize.Value)).AddTo(this.CompositeDisposable);
		this.ItemSize
			.Subscribe(x => this.RowHeight.Value = ToRowHeight(x))
			.AddTo(this.CompositeDisposable);

		this.AllColumns = [
			this.ThumbnailColumn,
			this.FileNameColumn,
			this.ResolutionColumn,
			this.FileSizeColumn,
			this.CreationTimeColumn,
			this.RateColumn,
		];
	}

	/// <summary>
	/// 行の高さ（サムネイルの一辺）を取得します。
	/// グリッド表示と共有しているサムネイルサイズから、一覧として読みやすい高さに換算した値です。
	/// </summary>
	public BindableReactiveProperty<double> RowHeight {
		get;
	}

	/// <summary>サムネイル列を取得します。</summary>
	public ListViewerColumn ThumbnailColumn {
		get;
	}

	/// <summary>ファイル名列を取得します。</summary>
	public ListViewerColumn FileNameColumn {
		get;
	}

	/// <summary>解像度列を取得します。</summary>
	public ListViewerColumn ResolutionColumn {
		get;
	}

	/// <summary>ファイルサイズ列を取得します。</summary>
	public ListViewerColumn FileSizeColumn {
		get;
	}

	/// <summary>作成日時列を取得します。</summary>
	public ListViewerColumn CreationTimeColumn {
		get;
	}

	/// <summary>評価列を取得します。</summary>
	public ListViewerColumn RateColumn {
		get;
	}

	/// <summary>
	/// ヘッダー右クリックメニュー用の列一覧。
	/// 並び替えは行わないため固定順序。
	/// </summary>
	public ObservableCollection<ListViewerColumn> AllColumns {
		get;
	}

	/// <summary>
	/// サムネイルサイズをリスト表示の行の高さに換算します。
	/// サイズの 1/4 を 4px 単位に丸め、<see cref="MinRowHeight"/> から <see cref="MaxRowHeight"/> の範囲に収めます。
	/// </summary>
	/// <param name="itemSize">グリッド表示と共有しているサムネイルサイズ。</param>
	/// <returns>行の高さ（px）。</returns>
	public static double ToRowHeight(int itemSize) {
		var height = Math.Round(itemSize / 16.0, MidpointRounding.AwayFromZero) * 4;
		return Math.Clamp(height, MinRowHeight, MaxRowHeight);
	}

	/// <summary>
	/// 列の表示・非表示を切り替える。
	/// </summary>
	public void ToggleColumnVisibility(string columnId) {
		var column = this.AllColumns.FirstOrDefault(x => x.Id == columnId);
		if (column is null || !column.CanHide) {
			return;
		}
		column.IsVisible.Value = !column.IsVisible.Value;
	}
}