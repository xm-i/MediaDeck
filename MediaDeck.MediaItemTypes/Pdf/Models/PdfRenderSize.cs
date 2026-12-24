namespace MediaDeck.MediaItemTypes.Pdf.Models;

/// <summary>
/// PDF ページを描画するときの出力サイズを計算するユーティリティ。
/// </summary>
public static class PdfRenderSize {
	/// <summary>
	/// ページの縦横比を保ったまま、指定した枠に収まる描画サイズを計算します。
	/// 描画 API に幅と高さの両方を枠の大きさで渡すと、ページが枠の形に引き伸ばされるため、この結果を渡します。
	/// </summary>
	/// <param name="pageWidth">ページの幅。</param>
	/// <param name="pageHeight">ページの高さ。</param>
	/// <param name="maxWidth">枠の幅。</param>
	/// <param name="maxHeight">枠の高さ。</param>
	/// <returns>描画する幅と高さ（それぞれ 1 以上）。ページサイズが不正な場合は枠の大きさ。</returns>
	public static (uint Width, uint Height) FitWithin(double pageWidth, double pageHeight, int maxWidth, int maxHeight) {
		ArgumentOutOfRangeException.ThrowIfLessThan(maxWidth, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxHeight, 1);

		if (!double.IsFinite(pageWidth) || !double.IsFinite(pageHeight) || pageWidth <= 0 || pageHeight <= 0) {
			return ((uint)maxWidth, (uint)maxHeight);
		}

		var scale = Math.Min(maxWidth / pageWidth, maxHeight / pageHeight);
		var width = Math.Clamp((int)Math.Round(pageWidth * scale), 1, maxWidth);
		var height = Math.Clamp((int)Math.Round(pageHeight * scale), 1, maxHeight);
		return ((uint)width, (uint)height);
	}

	/// <summary>
	/// 詳細ビューアでページを描画するときの、1 辺の最大ピクセル数。大きな画面や高 DPI でもメモリを使いすぎないよう制限します。
	/// </summary>
	public const int MaxViewportRenderSide = 4096;

	/// <summary>
	/// 詳細ビューアの表示領域に合わせて、ページを描画するピクセルサイズを計算します。
	/// 表示領域の大きさがまだ分からない場合（レイアウト前など）は、ページの大きさ（DIP）で描画します。
	/// どちらの場合も 1 辺が <paramref name="maxSide"/> を超えないようにします。
	/// </summary>
	/// <param name="pageWidth">ページの幅（DIP）。</param>
	/// <param name="pageHeight">ページの高さ（DIP）。</param>
	/// <param name="viewportPixelWidth">表示領域の幅（物理ピクセル）。</param>
	/// <param name="viewportPixelHeight">表示領域の高さ（物理ピクセル）。</param>
	/// <param name="maxSide">1 辺の最大ピクセル数。</param>
	/// <returns>描画する幅と高さ（それぞれ 1 以上）。</returns>
	public static (uint Width, uint Height) FitViewport(
		double pageWidth,
		double pageHeight,
		double viewportPixelWidth,
		double viewportPixelHeight,
		int maxSide = MaxViewportRenderSide) {
		ArgumentOutOfRangeException.ThrowIfLessThan(maxSide, 1);

		var hasViewport = double.IsFinite(viewportPixelWidth)
			&& double.IsFinite(viewportPixelHeight)
			&& viewportPixelWidth >= 1
			&& viewportPixelHeight >= 1;
		if (hasViewport) {
			var boxWidth = ToClampedPixels(viewportPixelWidth, maxSide);
			var boxHeight = ToClampedPixels(viewportPixelHeight, maxSide);
			return FitWithin(pageWidth, pageHeight, boxWidth, boxHeight);
		}

		if (!double.IsFinite(pageWidth) || !double.IsFinite(pageHeight) || pageWidth <= 0 || pageHeight <= 0) {
			return ((uint)maxSide, (uint)maxSide);
		}

		// 表示領域が分からないときはページの大きさで描き、上限を超える場合だけ縦横比を保って縮める
		var pageBoxWidth = ToClampedPixels(pageWidth, maxSide);
		var pageBoxHeight = ToClampedPixels(pageHeight, maxSide);
		return FitWithin(pageWidth, pageHeight, pageBoxWidth, pageBoxHeight);
	}

	/// <summary>
	/// 表示中の描画サイズに比べて、表示領域に合わせた描画サイズが十分に大きいかどうかを判定します。
	/// ウィンドウの拡大や DPI の変化で画像が粗くなる場合だけ描き直し、小さくなる場合や差がわずかな場合は描き直しません。
	/// </summary>
	/// <param name="currentWidth">表示中の描画の幅。</param>
	/// <param name="currentHeight">表示中の描画の高さ。</param>
	/// <param name="candidateWidth">表示領域に合わせた描画の幅。</param>
	/// <param name="candidateHeight">表示領域に合わせた描画の高さ。</param>
	/// <returns>描き直すべき場合は <c>true</c>。</returns>
	public static bool ShouldRerender(uint currentWidth, uint currentHeight, uint candidateWidth, uint candidateHeight) {
		const double threshold = 1.1;
		return candidateWidth > currentWidth * threshold || candidateHeight > currentHeight * threshold;
	}

	/// <summary>
	/// 長さを四捨五入して 1 以上 <paramref name="maxSide"/> 以下のピクセル数にします。
	/// </summary>
	/// <param name="length">長さ。</param>
	/// <param name="maxSide">上限。</param>
	/// <returns>ピクセル数。</returns>
	private static int ToClampedPixels(double length, int maxSide) {
		return (int)Math.Clamp(Math.Round(length), 1, maxSide);
	}
}