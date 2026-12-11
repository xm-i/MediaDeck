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
}