using MediaDeck.Composition.Enum;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="WrapViewerViewModel.CalculateColumnCount"/> および <see cref="WrapViewerViewModel.CalculateItemWidth"/> の単体テスト。
/// </summary>
public sealed class WrapViewerItemWidthTests {
	/// <summary>
	/// 全体を表示するときはサムネイルサイズ、枠いっぱいに表示するときと引き伸ばすときはカードの幅まで広げる指定（NaN）になることを検証します。
	/// </summary>
	/// <param name="fitMode">サムネイルの枠への合わせ方。</param>
	/// <param name="expected">期待される幅（DIP）。</param>
	[Theory]
	[InlineData(ThumbnailFitMode.Contain, 150)]
	[InlineData(ThumbnailFitMode.Cover, double.NaN)]
	public void CalculateCardContentWidth_DependsOnFitMode(ThumbnailFitMode fitMode, double expected) {
		WrapViewerViewModel.CalculateCardContentWidth(150, fitMode).Equals(expected).ShouldBeTrue();
	}

	/// <summary>
	/// 利用可能幅とサムネイルサイズから想定される列数を返すことを検証します。
	/// </summary>
	/// <param name="availableWidth">グリッドの利用可能幅（DIP）。</param>
	/// <param name="itemSize">サムネイルサイズ（DIP）。</param>
	/// <param name="expectedColumns">期待される列数。</param>
	[Theory]
	[InlineData(984, 102, 8)]
	[InlineData(1034, 102, 8)]
	[InlineData(150, 200, 1)]
	[InlineData(0, 150, 0)]
	[InlineData(-10, 150, 0)]
	[InlineData(double.NaN, 150, 0)]
	[InlineData(double.PositiveInfinity, 150, 0)]
	[InlineData(double.NegativeInfinity, 150, 0)]
	public void CalculateColumnCount_ReturnsExpectedColumns(double availableWidth, int itemSize, int expectedColumns) {
		WrapViewerViewModel.CalculateColumnCount(availableWidth, itemSize).ShouldBe(expectedColumns);
	}

	/// <summary>
	/// 拡大率 150% で折り返しが発生していた幅（1 枚目相当）でも、整数 DIP かつ四捨五入・切り上げ両方で
	/// 2 物理 px の余裕を残して 8 列が収まることを検証します。
	/// </summary>
	/// <param name="availableWidth">グリッドの利用可能幅（DIP）。</param>
	/// <param name="itemSize">サムネイルサイズ（DIP）。</param>
	/// <param name="scale">ディスプレイの拡大率。</param>
	/// <param name="expectedColumns">期待される列数。</param>
	[Theory]
	[InlineData(980, 102, 1.5, 8)]
	[InlineData(984, 102, 1.5, 8)]
	[InlineData(986, 102, 1.5, 8)]
	[InlineData(990, 102, 1.5, 8)]
	[InlineData(996, 102, 1.5, 8)]
	public void CalculateItemWidth_At150PercentScale_FitsExpectedColumns(
		double availableWidth,
		int itemSize,
		double scale,
		int expectedColumns) {
		double itemWidth = WrapViewerViewModel.CalculateItemWidth(availableWidth, itemSize, scale);
		int availablePhysicalWidth = (int)Math.Floor((availableWidth * scale) + 1e-3);
		int roundedItemPhysicalWidth = LayoutRoundToPhysicalPixels((float)itemWidth, scale);
		int ceilingItemPhysicalWidth = CeilingToPhysicalPixels((float)itemWidth, scale);
		float roundedItemDip = (float)(roundedItemPhysicalWidth / scale);
		float availableWidthFloat = (float)availableWidth;

		Math.Floor(itemWidth).ShouldBe(itemWidth);
		(roundedItemPhysicalWidth * expectedColumns).ShouldBeLessThanOrEqualTo(availablePhysicalWidth - 2);
		(ceilingItemPhysicalWidth * expectedColumns).ShouldBeLessThanOrEqualTo(availablePhysicalWidth - 2);
		((int)(availableWidthFloat / roundedItemDip)).ShouldBeGreaterThanOrEqualTo(expectedColumns);
		(roundedItemDip * expectedColumns).ShouldBeLessThanOrEqualTo(availableWidthFloat);
	}

	/// <summary>
	/// 拡大率 150% で 2 枚目の再現幅帯（1544〜1562 物理 px = 1029.33〜1041.33 DIP）において、
	/// 整数 DIP かつ四捨五入・切り上げ両方で 2 物理 px の余裕を残して 8 列が収まることを検証します。
	/// </summary>
	[Fact]
	public void CalculateItemWidth_At150PercentSecondScreenshotRange_FitsEightColumns() {
		const int itemSize = 102;
		const double scale = 1.5;
		const int expectedColumns = 8;

		for (int physicalWidth = 1544; physicalWidth <= 1562; physicalWidth++) {
			float availableWidthFloat = (float)(physicalWidth / scale);
			double availableWidth = availableWidthFloat;

			double itemWidth = WrapViewerViewModel.CalculateItemWidth(availableWidth, itemSize, scale);
			int roundedItemPhysicalWidth = LayoutRoundToPhysicalPixels((float)itemWidth, scale);
			int ceilingItemPhysicalWidth = CeilingToPhysicalPixels((float)itemWidth, scale);

			Math.Floor(itemWidth).ShouldBe(itemWidth, $"physicalWidth={physicalWidth}, itemWidth={itemWidth}");
			(roundedItemPhysicalWidth * expectedColumns).ShouldBeLessThanOrEqualTo(
				physicalWidth - 2,
				$"physicalWidth={physicalWidth}, itemWidth={itemWidth}, roundedItemPhysicalWidth={roundedItemPhysicalWidth}");
			(ceilingItemPhysicalWidth * expectedColumns).ShouldBeLessThanOrEqualTo(
				physicalWidth - 2,
				$"physicalWidth={physicalWidth}, itemWidth={itemWidth}, ceilingItemPhysicalWidth={ceilingItemPhysicalWidth}");
			itemWidth.ShouldBeGreaterThanOrEqualTo(itemSize + WrapViewerViewModel.ItemMinimumHorizontalMargin);
		}
	}

	/// <summary>
	/// 複数の DPI スケール・幅・サムネイルサイズの組み合わせで、整数 DIP・丸め切り上げ耐性・float 演算・最小幅が
	/// すべて満たされることを網羅検証します。
	/// </summary>
	[Fact]
	public void CalculateItemWidth_AcrossDpiScalesAndWidths_NeverDropsColumn() {
		double[] scales = [1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 3.0];
		int[] itemSizes = [50, 80, 100, 102, 110, 150, 200, 300, 500];

		foreach (double scale in scales) {
			int minPhysicalWidth = (int)Math.Ceiling(200 * scale);
			int maxPhysicalWidth = (int)Math.Ceiling(2600 * scale);

			foreach (int itemSize in itemSizes) {
				for (int physicalWidth = minPhysicalWidth; physicalWidth <= maxPhysicalWidth; physicalWidth++) {
					float availableWidthFloat = (float)(physicalWidth / scale);
					double availableWidth = availableWidthFloat;
					int expectedColumns = WrapViewerViewModel.CalculateColumnCount(availableWidth, itemSize);

					double itemWidth = WrapViewerViewModel.CalculateItemWidth(availableWidth, itemSize, scale);
					int roundedItemPhysicalWidth = LayoutRoundToPhysicalPixels((float)itemWidth, scale);
					int ceilingItemPhysicalWidth = CeilingToPhysicalPixels((float)itemWidth, scale);

					int requiredSlack = expectedColumns > 1 ? 2 : 0;
					(roundedItemPhysicalWidth * expectedColumns).ShouldBeLessThanOrEqualTo(
						physicalWidth - requiredSlack,
						$"scale={scale}, itemSize={itemSize}, physicalWidth={physicalWidth}, expectedColumns={expectedColumns}, itemWidth={itemWidth}, roundedItemPhysicalWidth={roundedItemPhysicalWidth}");
					(ceilingItemPhysicalWidth * expectedColumns).ShouldBeLessThanOrEqualTo(
						physicalWidth - requiredSlack,
						$"ceiling overflow: scale={scale}, itemSize={itemSize}, physicalWidth={physicalWidth}, expectedColumns={expectedColumns}, itemWidth={itemWidth}, ceilingItemPhysicalWidth={ceilingItemPhysicalWidth}");

					if (expectedColumns > 1) {
						Math.Floor(itemWidth).ShouldBe(
							itemWidth,
							$"non-integer DIP: scale={scale}, itemSize={itemSize}, physicalWidth={physicalWidth}, expectedColumns={expectedColumns}, itemWidth={itemWidth}");

						itemWidth.ShouldBeGreaterThanOrEqualTo(
							itemSize + WrapViewerViewModel.ItemMinimumHorizontalMargin,
							$"below min card width: scale={scale}, itemSize={itemSize}, physicalWidth={physicalWidth}, expectedColumns={expectedColumns}, itemWidth={itemWidth}");

						float roundedItemDip = (float)(roundedItemPhysicalWidth / scale);
						((int)(availableWidthFloat / roundedItemDip)).ShouldBeGreaterThanOrEqualTo(
							expectedColumns,
							$"float division dropped column: scale={scale}, itemSize={itemSize}, physicalWidth={physicalWidth}, expectedColumns={expectedColumns}, roundedItemDip={roundedItemDip}");
						(roundedItemDip * expectedColumns).ShouldBeLessThanOrEqualTo(
							availableWidthFloat,
							$"float multiplication overflowed: scale={scale}, itemSize={itemSize}, physicalWidth={physicalWidth}, expectedColumns={expectedColumns}, roundedItemDip={roundedItemDip}");
					}
				}
			}
		}
	}

	/// <summary>
	/// 1 列しか収まらない狭い幅でも、利用可能幅に収まる正の値が返されることを検証します。
	/// </summary>
	[Fact]
	public void CalculateItemWidth_SingleColumn_FitsAvailableWidth() {
		const double availableWidth = 150.0;
		const int itemSize = 200;
		const double scale = 1.5;

		double itemWidth = WrapViewerViewModel.CalculateItemWidth(availableWidth, itemSize, scale);

		itemWidth.ShouldBeGreaterThan(0);
		itemWidth.ShouldBeLessThanOrEqualTo(availableWidth);
		LayoutRoundToPhysicalPixels((float)itemWidth, scale).ShouldBeLessThanOrEqualTo((int)Math.Floor((availableWidth * scale) + 1e-3));
	}

	/// <summary>
	/// 利用可能幅が 0 以下または非有限値のときに <see cref="double.NaN"/> を返すことを検証します。
	/// </summary>
	/// <param name="availableWidth">異常な利用可能幅。</param>
	[Theory]
	[InlineData(0)]
	[InlineData(-10)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void CalculateItemWidth_InvalidAvailableWidth_ReturnsNaN(double availableWidth) {
		double itemWidth = WrapViewerViewModel.CalculateItemWidth(availableWidth, 150, 1.5);

		double.IsNaN(itemWidth).ShouldBeTrue();
	}

	/// <summary>
	/// 拡大率が 0 以下または非有限値のときに 1.0 へフォールバックして有効な幅を返すことを検証します。
	/// </summary>
	/// <param name="rasterizationScale">異常な拡大率。</param>
	[Theory]
	[InlineData(0)]
	[InlineData(-1.5)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void CalculateItemWidth_InvalidScale_FallsBackToScaleOne(double rasterizationScale) {
		const double availableWidth = 984.0;
		const int itemSize = 102;

		double actual = WrapViewerViewModel.CalculateItemWidth(availableWidth, itemSize, rasterizationScale);
		double expected = WrapViewerViewModel.CalculateItemWidth(availableWidth, itemSize, 1.0);

		actual.ShouldBe(expected);
	}

	/// <summary>
	/// WinUI の LayoutRound（四捨五入）を物理ピクセル整数値で模擬します。
	/// </summary>
	/// <param name="valueDip">対象の値（DIP）。</param>
	/// <param name="scale">拡大率。</param>
	/// <returns>丸め後の物理ピクセル数。</returns>
	private static int LayoutRoundToPhysicalPixels(float valueDip, double scale) {
		return (int)Math.Floor(((double)valueDip * scale) + 0.5);
	}

	/// <summary>
	/// 最悪ケースの切り上げ丸めを物理ピクセル整数値で模擬します。
	/// </summary>
	/// <param name="valueDip">対象の値（DIP）。</param>
	/// <param name="scale">拡大率。</param>
	/// <returns>切り上げ後の物理ピクセル数。</returns>
	private static int CeilingToPhysicalPixels(float valueDip, double scale) {
		return (int)Math.Ceiling(((double)valueDip * scale) - 1e-6);
	}
}