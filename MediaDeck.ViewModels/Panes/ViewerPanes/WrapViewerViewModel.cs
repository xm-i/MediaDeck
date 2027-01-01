using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.ImageComparison;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムをグリッド状に折り返して並べるビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class WrapViewerViewModel : ViewerPaneViewModelBase {
	private readonly UiConfigModel _uiConfig;
	private readonly ThumbnailConfigModel _thumbnailConfig;

	/// <summary>
	/// <see cref="WrapViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filesManager">ファイル管理モデル</param>
	/// <param name="mediaContentLibraryViewModel">メディアコンテンツライブラリ ViewModel</param>
	/// <param name="searchConditionManagerViewModel">検索条件管理 ViewModel</param>
	/// <param name="tabState">タブ状態モデル</param>
	/// <param name="executionConfig">外部実行設定モデル</param>
	/// <param name="clipboardService">クリップボード操作サービス</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス</param>
	/// <param name="internalViewerLauncher">内部ビューアを開くための窓口</param>
	/// <param name="fileReanalyzer">ファイルを再解析するサービス</param>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel</param>
	/// <param name="comparison">画像を並べて比較する画面の ViewModel</param>
	/// <param name="uiConfig">UI 設定モデル</param>
	/// <param name="thumbnailConfig">サムネイル設定モデル</param>
	/// <param name="displayItemsConfig">カードに表示する項目の設定モデル</param>
	/// <param name="cardItemFormatter">カードに表示する項目の文字列を作るクラス</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public WrapViewerViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ExecutionConfigModel executionConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		FileReanalyzer fileReanalyzer,
		RateShortcutViewModel rateShortcut,
		ImageComparisonViewModel comparison,
		UiConfigModel uiConfig,
		ThumbnailConfigModel thumbnailConfig,
		DisplayItemsConfigModel displayItemsConfig,
		MediaCardItemFormatter cardItemFormatter,
		ITagsManager tagsManager,
		CustomPropertiesManager customProperties)
		: base(ViewerType.Wrap, "Wrap", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, uiConfig, clipboardService, fileRecycler, internalViewerLauncher, fileReanalyzer, rateShortcut, comparison) {
		this._uiConfig = uiConfig;
		this._thumbnailConfig = thumbnailConfig;
		this.CardContentWidth = this.ItemSize
			.CombineLatest(thumbnailConfig.FitMode, CalculateCardContentWidth)
			.ToBindableReactiveProperty(CalculateCardContentWidth(this.ItemSize.Value, thumbnailConfig.FitMode.Value))
			.AddTo(this.CompositeDisposable);
		this.CardLayout = CreateCardLayoutSource(displayItemsConfig, cardItemFormatter, tagsManager, customProperties)
			.ToBindableReactiveProperty(CreateCardLayout(displayItemsConfig, cardItemFormatter))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 動画のカードにマウスカーソルを載せたとき、音なしのプレビューを再生するかどうかを取得します。
	/// </summary>
	public bool IsVideoHoverPreviewEnabled {
		get {
			return this._uiConfig.VideoHoverPreview.Value;
		}
	}

	/// <summary>
	/// サムネイルの枠への合わせ方を取得します。
	/// </summary>
	public ThumbnailFitMode ThumbnailFitMode {
		get {
			return this._thumbnailConfig.FitMode.Value;
		}
	}

	/// <summary>
	/// 枠より小さい画像と動画を拡大せず、元の大きさで表示するかどうかを取得します。
	/// </summary>
	public bool IsThumbnailEnlargementDisabled {
		get {
			return this._thumbnailConfig.DisableEnlargement.Value;
		}
	}

	/// <summary>
	/// カードの中身の幅（DIP）を取得します。カードの幅いっぱいに広げるときは <see cref="double.NaN"/> です。
	/// </summary>
	public BindableReactiveProperty<double> CardContentWidth {
		get;
	}

	/// <summary>
	/// カードに表示する項目と並び順を取得します。
	/// </summary>
	public BindableReactiveProperty<MediaCardLayout> CardLayout {
		get;
	}

	/// <summary>
	/// カードに表示する項目と並び順を、設定が変わるたびに流します。
	/// </summary>
	/// <remarks>
	/// タグは、名前の変更や付け外しをしてもファイルの変更としては通知されない。カードにタグを表示しているときは、
	/// 並び順が同じでも新しいインスタンスを流し、表示中のカードを更新する。カスタムプロパティや選択肢の名前の変更も同じ。
	/// </remarks>
	/// <param name="displayItemsConfig">カードに表示する項目の設定モデル</param>
	/// <param name="formatter">項目の文字列を作るクラス</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <returns>カードに表示する項目と並び順</returns>
	internal static Observable<MediaCardLayout> CreateCardLayoutSource(
		DisplayItemsConfigModel displayItemsConfig,
		MediaCardItemFormatter formatter,
		ITagsManager tagsManager,
		CustomPropertiesManager customProperties) {
		var settingsChanged = Observable
			.Merge(
				displayItemsConfig.OverlayItems.AsUnitObservable(),
				displayItemsConfig.InfoRows.AsUnitObservable())
			.Select(_ => CreateCardLayout(displayItemsConfig, formatter));
		var tagsChanged = Observable
			.Merge(
				tagsManager.UsageCountChanged,
				tagsManager.TagChanged.AsUnitObservable(),
				tagsManager.Tags.ObserveRemove().AsUnitObservable())
			.Select(_ => CreateCardLayout(displayItemsConfig, formatter))
			.Where(x => x.ShowsTags);
		var customPropertiesChanged = customProperties.Definitions
			.Skip(1)
			.Select(_ => CreateCardLayout(displayItemsConfig, formatter))
			.Where(x => x.ShowsCustomProperties);
		return settingsChanged.Merge(tagsChanged).Merge(customPropertiesChanged);
	}

	/// <summary>
	/// 今の設定から、カードに表示する項目と並び順を作ります。
	/// </summary>
	/// <param name="displayItemsConfig">カードに表示する項目の設定モデル</param>
	/// <param name="formatter">項目の文字列を作るクラス</param>
	/// <returns>カードに表示する項目と並び順</returns>
	private static MediaCardLayout CreateCardLayout(DisplayItemsConfigModel displayItemsConfig, MediaCardItemFormatter formatter) {
		return new MediaCardLayout(
			DisplayItemCatalog.ResolveOverlayItems(displayItemsConfig.OverlayItems.Value),
			DisplayItemCatalog.ResolveInfoRows(displayItemsConfig.InfoRows.Value),
			formatter);
	}

	/// <summary>
	/// カードの中身の幅を求めます。カードはサムネイルサイズより少し広いため、
	/// 枠いっぱいに表示するときと引き伸ばすときはカードの幅まで広げ、左右に帯が残らないようにします。
	/// </summary>
	/// <param name="itemSize">サムネイルサイズ（DIP）。</param>
	/// <param name="fitMode">サムネイルの枠への合わせ方。</param>
	/// <returns>カードの中身の幅（DIP）。カードの幅いっぱいに広げるときは <see cref="double.NaN"/>。</returns>
	public static double CalculateCardContentWidth(int itemSize, ThumbnailFitMode fitMode) {
		return fitMode == ThumbnailFitMode.Contain ? itemSize : double.NaN;
	}

	/// <summary>
	/// 1 アイテムあたりの最小幅を計算する際にサムネイルサイズへ加算する余白（DIP）。
	/// <see cref="ItemMinimumHorizontalMargin"/> に余裕を加えた値。
	/// </summary>
	public const double ItemHorizontalMarginAllowance = 20;

	/// <summary>
	/// 自動補正時に下回らないようにするカード左右の最小余白（DIP）。
	/// GalleryCardStyle の左右 Margin（4 + 4 = 8）と左右 Padding（4 + 4 = 8）に、ハイコントラストでだけ出す左右の枠（1 + 1 = 2）を加えた合計。
	/// </summary>
	public const double ItemMinimumHorizontalMargin = 18;

	/// <summary>
	/// 表示領域の幅とサムネイルサイズから、1 行に並べる列数を計算します。
	/// </summary>
	/// <param name="availableWidth">グリッドの利用可能幅（DIP）。</param>
	/// <param name="itemSize">サムネイルサイズ（DIP）。</param>
	/// <returns>1 行あたりの列数（1 以上）。利用可能幅が 0 以下または非有限値の場合は 0。</returns>
	public static int CalculateColumnCount(double availableWidth, int itemSize) {
		if (!double.IsFinite(availableWidth) || availableWidth <= 0) {
			return 0;
		}

		double minWidth = Math.Max(1.0, itemSize + ItemHorizontalMarginAllowance);
		return (int)Math.Max(1, Math.Floor(availableWidth / minWidth));
	}

	/// <summary>
	/// 表示領域の幅・サムネイルサイズ・ディスプレイの拡大率から、
	/// <c>ItemsWrapGrid.ItemWidth</c> に設定する 1 列あたりの幅（DIP）を計算します。
	/// 非整数拡大率（125%・150% 等）でのレイアウト丸めや浮動小数点誤差により
	/// 最終列が次行へ押し出されるのを防ぐため、物理ピクセル単位で 2px 分の余裕を残し、
	/// 切り上げ後も収まる最大の整数 DIP を返します。
	/// </summary>
	/// <param name="availableWidth">グリッドの利用可能幅（DIP）。</param>
	/// <param name="itemSize">サムネイルサイズ（DIP）。</param>
	/// <param name="rasterizationScale">ディスプレイの拡大率（例: 100% は 1.0、150% は 1.5）。</param>
	/// <returns>1 列あたりの幅（DIP）。利用可能幅が 0 以下または非有限値の場合は <see cref="double.NaN"/>。</returns>
	public static double CalculateItemWidth(double availableWidth, int itemSize, double rasterizationScale) {
		int columns = CalculateColumnCount(availableWidth, itemSize);
		if (columns <= 0) {
			return double.NaN;
		}

		double scale = double.IsFinite(rasterizationScale) && rasterizationScale > 0
			? rasterizationScale
			: 1.0;

		double availablePhysicalWidth = Math.Floor((availableWidth * scale) + 1e-3);
		if (availablePhysicalWidth <= 1.0) {
			return availableWidth;
		}

		if (columns == 1) {
			double singleDip = Math.Floor(availableWidth);
			if (singleDip >= 1.0 && Math.Ceiling((singleDip * scale) - 1e-6) <= availablePhysicalWidth) {
				return singleDip;
			}
			return availablePhysicalWidth / scale;
		}

		// 親コンテナとの 1〜2 物理 px の丸め差や float 変換誤差を吸収するため 2 物理 px の余裕を確保し、
		// さらに非整数 DIP に起因する丸め切り上げを避けるため整数 DIP で切り上げ後も収まる最大値を選ぶ
		double usablePhysicalWidth = availablePhysicalWidth - 2.0;
		if (usablePhysicalWidth < columns) {
			return Math.Floor(availablePhysicalWidth / columns) / scale;
		}

		int candidateDip = (int)Math.Floor(usablePhysicalWidth / (columns * scale));
		while (candidateDip > 1 && (Math.Ceiling((candidateDip * scale) - 1e-6) * columns) > usablePhysicalWidth) {
			candidateDip--;
		}

		if (candidateDip < 1) {
			return Math.Floor(usablePhysicalWidth / columns) / scale;
		}

		return candidateDip;
	}
}