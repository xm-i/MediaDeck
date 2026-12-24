using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.ImageComparison;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムをグリッド状に折り返して並べるビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class WrapViewerViewModel(
	FilesManager filesManager,
	MediaContentLibraryViewModel mediaContentLibraryViewModel,
	SearchConditionManagerViewModel searchConditionManagerViewModel,
	TabStateModel tabState,
	ExecutionConfigModel executionConfig,
	IClipboardService clipboardService,
	FileRecycler fileRecycler,
	FileReanalyzer fileReanalyzer,
	RateShortcutViewModel rateShortcut,
	ImageComparisonViewModel comparison,
	UiConfigModel uiConfig)
	: ViewerPaneViewModelBase(ViewerType.Wrap, "Wrap", "\uE80A", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, clipboardService, fileRecycler, fileReanalyzer, rateShortcut, comparison) {
	private readonly UiConfigModel _uiConfig = uiConfig;

	/// <summary>
	/// 動画のカードにマウスカーソルを載せたとき、音なしのプレビューを再生するかどうかを取得します。
	/// </summary>
	public bool IsVideoHoverPreviewEnabled {
		get {
			return this._uiConfig.VideoHoverPreview.Value;
		}
	}

	/// <summary>
	/// 1 アイテムあたりの最小幅を計算する際にサムネイルサイズへ加算する余白（DIP）。
	/// MediaCardStyle の左右 Margin（4 + 4 = 8）に余裕を加えた値。
	/// </summary>
	public const double ItemHorizontalMarginAllowance = 12;

	/// <summary>
	/// 自動補正時に下回らないようにするカード左右の最小余白（DIP）。
	/// MediaCardStyle の左右 Margin（4 + 4 = 8）と左右 BorderThickness（1 + 1 = 2）の合計。
	/// </summary>
	public const double ItemMinimumHorizontalMargin = 10;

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