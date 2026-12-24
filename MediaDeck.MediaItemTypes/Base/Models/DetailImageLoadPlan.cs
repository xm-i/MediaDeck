using System.Collections.Generic;
using System.IO;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 詳細ビューアにおける画像の段階的読み込みステージを表します。
/// </summary>
public enum DetailImageLoadStage {
	/// <summary>
	/// 300px 相当の軽量サムネイル表示。
	/// </summary>
	Thumbnail,

	/// <summary>
	/// 表示領域の物理ピクセルサイズに合わせた縮小デコード表示。
	/// </summary>
	ViewportFitted,

	/// <summary>
	/// デコード縮小なしのオリジナル解像度表示。
	/// </summary>
	FullResolution,
}

/// <summary>
/// 詳細ビューアの画像デコード計画を表します。
/// </summary>
/// <param name="Uri">読み込む画像の URI。</param>
/// <param name="Stage">読み込みステージ。</param>
/// <param name="DecodePixelWidth">デコード指定幅（0 の場合は指定なし）。</param>
/// <param name="DecodePixelHeight">デコード指定高さ（0 の場合は指定なし）。</param>
/// <param name="IsFullResolution">オリジナル解像度（縮小なし）かどうか。</param>
public readonly record struct DetailImageDecodePlan(
	string Uri,
	DetailImageLoadStage Stage,
	int DecodePixelWidth,
	int DecodePixelHeight,
	bool IsFullResolution);

/// <summary>
/// 詳細ビューアでの画像表示において、300px サムネイル・画面サイズデコード・フルサイズデコードの計画を決定します。
/// </summary>
public static class DetailImageLoadPlanner {
	private const int DecodeBucketStep = 128;

	private static readonly HashSet<string> AnimatedImageExtensions = new(StringComparer.OrdinalIgnoreCase) {
		".gif",
		".webp",
		".apng",
	};

	/// <summary>
	/// 指定されたファイルパスがアニメーション画像候補の拡張子を持つかどうかを判定します。
	/// </summary>
	/// <param name="filePath">判定対象のファイルパス。</param>
	/// <returns>アニメーション画像候補の場合は <c>true</c>。</returns>
	public static bool IsAnimatedImagePath(string? filePath) {
		if (string.IsNullOrEmpty(filePath)) {
			return false;
		}
		var ext = Path.GetExtension(filePath);
		return !string.IsNullOrEmpty(ext) && AnimatedImageExtensions.Contains(ext);
	}

	/// <summary>
	/// Stage 1（300px 相当の軽量サムネイル）のデコード計画を作成します。
	/// フィルムストリップの <c>ThumbnailImage</c> と同一条件を選択することでキャッシュヒットを高めます。
	/// </summary>
	/// <param name="smallThumbnailUri">小さいサムネイルの URI。</param>
	/// <param name="smallThumbnailSize">小さいサムネイルの作成サイズ。</param>
	/// <param name="sourceWidth">元画像の幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元画像の高さ（不明時は null または 0 以下）。</param>
	/// <returns>サムネイル用デコード計画。</returns>
	public static DetailImageDecodePlan CreateThumbnailPlan(
		string smallThumbnailUri,
		int smallThumbnailSize,
		int? sourceWidth,
		int? sourceHeight) {
		var selection = ThumbnailDisplaySelector.Select(
			smallThumbnailUri,
			largeUri: null,
			smallThumbnailSize,
			displayPhysicalPixels: 1,
			sourceWidth,
			sourceHeight,
			forceSmall: true);

		return new DetailImageDecodePlan(
			selection.Uri,
			DetailImageLoadStage.Thumbnail,
			selection.DecodePixelWidth,
			selection.DecodePixelHeight,
			IsFullResolution: false);
	}

	/// <summary>
	/// Stage 2（表示領域サイズデコード）または Stage 3（フルサイズ）のデコード計画を作成します。
	/// </summary>
	/// <param name="sourceUri">高解像度ソース（元画像または大きいサムネイル）の URI。</param>
	/// <param name="filePath">元ファイルパス（アニメーション形式の判定に使用）。</param>
	/// <param name="viewportWidth">表示領域の幅（DIP）。</param>
	/// <param name="viewportHeight">表示領域の高さ（DIP）。</param>
	/// <param name="rasterizationScale">表示領域のラスター化スケール（DPI 倍率）。</param>
	/// <param name="sourceWidth">元画像の幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元画像の高さ（不明時は null または 0 以下）。</param>
	/// <param name="requireFullResolution">ズーム時などフルサイズ表示を要求するかどうか。</param>
	/// <param name="plan">作成されたデコード計画。</param>
	/// <returns>計画を作成できた場合は <c>true</c>。レイアウト未確定または URI 不正の場合は <c>false</c>。</returns>
	public static bool TryCreateHighResPlan(
		string sourceUri,
		string? filePath,
		double viewportWidth,
		double viewportHeight,
		double rasterizationScale,
		int? sourceWidth,
		int? sourceHeight,
		bool requireFullResolution,
		out DetailImageDecodePlan plan) {
		if (string.IsNullOrEmpty(sourceUri)) {
			plan = default;
			return false;
		}

		// WinUI 3 の BitmapImage は DecodePixel 指定時にアニメーションが停止するため、対象形式は常にオリジナル解像度で読み込む
		if (requireFullResolution || IsAnimatedImagePath(filePath)) {
			plan = new DetailImageDecodePlan(
				sourceUri,
				DetailImageLoadStage.FullResolution,
				0,
				0,
				IsFullResolution: true);
			return true;
		}

		if (viewportWidth <= 0 || viewportHeight <= 0) {
			plan = default;
			return false;
		}

		if (sourceWidth is not > 0 || sourceHeight is not > 0) {
			plan = new DetailImageDecodePlan(
				sourceUri,
				DetailImageLoadStage.FullResolution,
				0,
				0,
				IsFullResolution: true);
			return true;
		}

		var effectiveScale = rasterizationScale > 0 ? rasterizationScale : 1.0;
		var viewportMaxPx = (int)Math.Ceiling(Math.Max(viewportWidth, viewportHeight) * effectiveScale);
		var bucketPx = RoundUpBucket(viewportMaxPx, DecodeBucketStep);
		var sourceLongSide = Math.Max(sourceWidth.Value, sourceHeight.Value);

		if (sourceLongSide <= bucketPx) {
			plan = new DetailImageDecodePlan(
				sourceUri,
				DetailImageLoadStage.FullResolution,
				0,
				0,
				IsFullResolution: true);
			return true;
		}

		var (decodeWidth, decodeHeight) = sourceWidth.Value >= sourceHeight.Value
			? (bucketPx, 0)
			: (0, bucketPx);

		plan = new DetailImageDecodePlan(
			sourceUri,
			DetailImageLoadStage.ViewportFitted,
			decodeWidth,
			decodeHeight,
			IsFullResolution: false);
		return true;
	}

	/// <summary>
	/// 指定した拡大率で表示するのに必要な大きさでデコードする計画を作成します。
	/// 複数の画像を並べて比較するとき、拡大していない画像まで元の解像度で読み込まないために使います。
	/// </summary>
	/// <param name="sourceUri">高解像度ソース（元画像または大きいサムネイル）の URI。</param>
	/// <param name="filePath">元ファイルパス（アニメーション形式の判定に使用）。</param>
	/// <param name="viewportWidth">表示領域の幅（DIP）。</param>
	/// <param name="viewportHeight">表示領域の高さ（DIP）。</param>
	/// <param name="rasterizationScale">表示領域のラスター化スケール（DPI 倍率）。</param>
	/// <param name="zoomFactor">拡大率（1 が全体表示）。</param>
	/// <param name="sourceWidth">元画像の幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元画像の高さ（不明時は null または 0 以下）。</param>
	/// <param name="plan">作成されたデコード計画。</param>
	/// <returns>計画を作成できた場合は <c>true</c>。レイアウト未確定または URI 不正の場合は <c>false</c>。</returns>
	public static bool TryCreateZoomedPlan(
		string sourceUri,
		string? filePath,
		double viewportWidth,
		double viewportHeight,
		double rasterizationScale,
		double zoomFactor,
		int? sourceWidth,
		int? sourceHeight,
		out DetailImageDecodePlan plan) {
		if (string.IsNullOrEmpty(sourceUri) || viewportWidth <= 0 || viewportHeight <= 0) {
			plan = default;
			return false;
		}

		// 拡大して表示する大きさは、拡大率の分だけ広い表示領域に全体を収めたときの大きさと同じになる
		var effectiveZoom = Math.Max(1.0, zoomFactor);
		var (decodeWidth, decodeHeight, isFullResolution) = CalculateViewportFitDecodeSize(
			filePath,
			sourceWidth ?? 0,
			sourceHeight ?? 0,
			viewportWidth * effectiveZoom,
			viewportHeight * effectiveZoom,
			rasterizationScale);

		plan = new DetailImageDecodePlan(
			sourceUri,
			isFullResolution ? DetailImageLoadStage.FullResolution : DetailImageLoadStage.ViewportFitted,
			decodeWidth,
			decodeHeight,
			isFullResolution);
		return true;
	}

	/// <summary>
	/// 動画等の大きいサムネイル（Stage 2）を表示領域サイズに合わせてデコードする計画を作成します。
	/// 表示領域が小さいサムネイルサイズ以下、または大きいサムネイルが未生成の場合は false を返します。
	/// </summary>
	/// <param name="smallThumbnailUri">小さいサムネイルの URI。</param>
	/// <param name="largeThumbnailUri">大きいサムネイルの URI。</param>
	/// <param name="smallThumbnailSize">小さいサムネイルの作成サイズ。</param>
	/// <param name="largeThumbnailSize">大きいサムネイルの作成サイズ（上限）。</param>
	/// <param name="viewportWidth">表示領域の幅（DIP）。</param>
	/// <param name="viewportHeight">表示領域の高さ（DIP）。</param>
	/// <param name="rasterizationScale">表示領域のラスター化スケール（DPI 倍率）。</param>
	/// <param name="sourceWidth">元メディアの幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元メディアの高さ（不明時は null または 0 以下）。</param>
	/// <param name="plan">作成されたデコード計画。</param>
	/// <returns>大きいサムネイルへ昇格すべき場合は <c>true</c>。</returns>
	public static bool TryCreateLargeThumbnailPlan(
		string smallThumbnailUri,
		string? largeThumbnailUri,
		int smallThumbnailSize,
		int? largeThumbnailSize,
		double viewportWidth,
		double viewportHeight,
		double rasterizationScale,
		int? sourceWidth,
		int? sourceHeight,
		out DetailImageDecodePlan plan) {
		if (string.IsNullOrEmpty(largeThumbnailUri)
			|| string.Equals(smallThumbnailUri, largeThumbnailUri, StringComparison.OrdinalIgnoreCase)
			|| viewportWidth <= 0
			|| viewportHeight <= 0) {
			plan = default;
			return false;
		}

		var effectiveScale = rasterizationScale > 0 ? rasterizationScale : 1.0;
		var displayPx = (int)Math.Ceiling(Math.Max(viewportWidth, viewportHeight) * effectiveScale);
		var selection = ThumbnailDisplaySelector.Select(
			smallThumbnailUri,
			largeThumbnailUri,
			smallThumbnailSize,
			displayPx,
			sourceWidth,
			sourceHeight,
			forceSmall: false,
			largeThumbnailSize: largeThumbnailSize);

		if (!selection.IsLarge) {
			plan = default;
			return false;
		}

		var isFullLarge = selection.DecodePixelWidth == 0 && selection.DecodePixelHeight == 0;
		plan = new DetailImageDecodePlan(
			selection.Uri,
			isFullLarge ? DetailImageLoadStage.FullResolution : DetailImageLoadStage.ViewportFitted,
			selection.DecodePixelWidth,
			selection.DecodePixelHeight,
			IsFullResolution: isFullLarge);
		return true;
	}

	/// <summary>
	/// 現在のデコード計画から候補計画へ再デコード（アップグレード）すべきかどうかを判定します。
	/// ウィンドウ縮小など解像度が下がる方向では再デコードを行いません。
	/// </summary>
	/// <param name="currentPlan">現在適用中の計画。</param>
	/// <param name="candidatePlan">新しい候補計画。</param>
	/// <returns>アップグレードすべき場合は <c>true</c>。</returns>
	public static bool ShouldUpgradeDecodeSize(DetailImageDecodePlan currentPlan, DetailImageDecodePlan candidatePlan) {
		if (currentPlan.IsFullResolution) {
			return false;
		}
		if (!string.Equals(currentPlan.Uri, candidatePlan.Uri, StringComparison.Ordinal)) {
			return true;
		}
		if (candidatePlan.IsFullResolution) {
			return true;
		}
		var currentMax = Math.Max(currentPlan.DecodePixelWidth, currentPlan.DecodePixelHeight);
		var candidateMax = Math.Max(candidatePlan.DecodePixelWidth, candidatePlan.DecodePixelHeight);
		return candidateMax > currentMax;
	}

	/// <summary>
	/// 拡大率に合わせて読み込む画像を、読み込み直すべきかどうかを判定します。
	/// 拡大中は解像度が足りないときだけ読み込み直し、全体表示では、拡大用の大きな画像を手放すために小さくなるときも読み込み直します。
	/// </summary>
	/// <param name="currentPlan">現在の計画（表示中または読み込み中）。</param>
	/// <param name="candidatePlan">今の拡大率に合わせた計画。</param>
	/// <param name="isFit">全体表示かどうか。</param>
	/// <returns>読み込み直すべき場合は <c>true</c>。</returns>
	public static bool ShouldReloadForZoom(DetailImageDecodePlan currentPlan, DetailImageDecodePlan candidatePlan, bool isFit) {
		return isFit
			? currentPlan != candidatePlan
			: ShouldUpgradeDecodeSize(currentPlan, candidatePlan);
	}

	/// <summary>
	/// 等倍表示（元画像の 1 ピクセルを画面の 1 ピクセルで表示）になる拡大率を計算します。
	/// 縮小デコード中でも元画像の解像度を優先して正確な拡大率を算出します。
	/// </summary>
	/// <param name="sourceWidth">元画像の幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元画像の高さ（不明時は null または 0 以下）。</param>
	/// <param name="bitmapPixelWidth">現在表示中のビットマップの幅。</param>
	/// <param name="bitmapPixelHeight">現在表示中のビットマップの高さ。</param>
	/// <param name="displayedWidth">画面上の表示幅（DIP）。</param>
	/// <param name="displayedHeight">画面上の表示高さ（DIP）。</param>
	/// <param name="rasterizationScale">ラスター化スケール（DPI 倍率）。</param>
	/// <returns>全体表示を 1 としたときの等倍の拡大率。</returns>
	public static double CalculateActualPixelZoomFactor(
		int? sourceWidth,
		int? sourceHeight,
		int bitmapPixelWidth,
		int bitmapPixelHeight,
		double displayedWidth,
		double displayedHeight,
		double rasterizationScale) {
		var displayedLongSide = Math.Max(displayedWidth, displayedHeight);
		if (displayedLongSide <= 0) {
			return 1.0;
		}

		var sourceLongSide = sourceWidth is > 0 && sourceHeight is > 0
			? Math.Max(sourceWidth.Value, sourceHeight.Value)
			: Math.Max(bitmapPixelWidth, bitmapPixelHeight);

		if (sourceLongSide <= 0) {
			return 1.0;
		}

		var effectiveScale = rasterizationScale > 0 ? rasterizationScale : 1.0;
		return sourceLongSide / (displayedLongSide * effectiveScale);
	}

	/// <summary>
	/// アーカイブ内ページ等の個別画像を表示領域に Uniform で収めるための物理デコードサイズを計算します。
	/// アニメーション形式や元画像が表示サイズ以下の場合は縮小指定なし（フルサイズ）を返します。
	/// </summary>
	/// <param name="entryOrFilePath">エントリ名またはファイルパス（アニメーション形式の判定に使用）。</param>
	/// <param name="sourceWidth">元画像の幅（ピクセル）。</param>
	/// <param name="sourceHeight">元画像の高さ（ピクセル）。</param>
	/// <param name="viewportWidth">表示領域の幅（DIP）。</param>
	/// <param name="viewportHeight">表示領域の高さ（DIP）。</param>
	/// <param name="rasterizationScale">表示領域のラスター化スケール（DPI 倍率）。</param>
	/// <returns>デコード幅・高さ（0 は指定なし）とフルサイズかどうかの組。</returns>
	public static (int DecodePixelWidth, int DecodePixelHeight, bool IsFullResolution) CalculateViewportFitDecodeSize(
		string? entryOrFilePath,
		int sourceWidth,
		int sourceHeight,
		double viewportWidth,
		double viewportHeight,
		double rasterizationScale) {
		if (IsAnimatedImagePath(entryOrFilePath)
			|| sourceWidth <= 0
			|| sourceHeight <= 0
			|| viewportWidth <= 0
			|| viewportHeight <= 0) {
			return (0, 0, true);
		}

		var effectiveScale = rasterizationScale > 0 ? rasterizationScale : 1.0;
		var viewportWidthPx = viewportWidth * effectiveScale;
		var viewportHeightPx = viewportHeight * effectiveScale;
		var fitScale = Math.Min(viewportWidthPx / sourceWidth, viewportHeightPx / sourceHeight);

		if (fitScale >= 1.0) {
			return (0, 0, true);
		}

		if (sourceWidth >= sourceHeight) {
			var fittedWidth = (int)Math.Ceiling(sourceWidth * fitScale);
			var bucketWidth = RoundUpBucket(fittedWidth, DecodeBucketStep);
			return bucketWidth >= sourceWidth ? (0, 0, true) : (bucketWidth, 0, false);
		}

		var fittedHeight = (int)Math.Ceiling(sourceHeight * fitScale);
		var bucketHeight = RoundUpBucket(fittedHeight, DecodeBucketStep);
		return bucketHeight >= sourceHeight ? (0, 0, true) : (0, bucketHeight, false);
	}

	private static int RoundUpBucket(int pixels, int step) {
		var clamped = Math.Max(1, pixels);
		return (clamped + step - 1) / step * step;
	}
}