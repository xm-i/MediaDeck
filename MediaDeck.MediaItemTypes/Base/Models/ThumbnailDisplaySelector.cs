using MediaDeck.Composition.Enum;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 表示するサムネイルの URI とデコードサイズ選択結果を表します。
/// </summary>
/// <param name="Uri">表示対象の URI。</param>
/// <param name="IsLarge">大きいサムネイル（または元画像）を選択したかどうか。</param>
/// <param name="DecodePixelWidth">デコード指定幅（0 の場合は指定なし）。</param>
/// <param name="DecodePixelHeight">デコード指定高さ（0 の場合は指定なし）。</param>
public readonly record struct ThumbnailDisplaySelection(string Uri, bool IsLarge, int DecodePixelWidth, int DecodePixelHeight);

/// <summary>
/// 表示領域の物理ピクセルサイズとサムネイル情報から、使用するサムネイル URI およびデコード解像度を決定します。
/// </summary>
public static class ThumbnailDisplaySelector {
	private const int DefaultSmallThumbnailSize = 300;
	private const int DecodeBucketStep = 128;

	/// <summary>
	/// 表示条件に応じた最適なサムネイルとデコードサイズを選択します。
	/// </summary>
	/// <param name="smallUri">小さいサムネイルの URI。</param>
	/// <param name="largeUri">大きいサムネイル（または元画像）の URI。存在しない場合は null。</param>
	/// <param name="smallThumbnailSize">小さいサムネイルの作成サイズ。</param>
	/// <param name="displayPhysicalPixels">表示領域の長辺（物理ピクセル）。</param>
	/// <param name="sourceWidth">元メディアの幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元メディアの高さ（不明時は null または 0 以下）。</param>
	/// <param name="forceSmall">大きいサムネイルの読み込み失敗時等に小さいサムネイルへ強制フォールバックするかどうか。</param>
	/// <param name="largeThumbnailSize">生成された大きいサムネイルの長辺上限サイズ（元ファイル直接使用時は null）。</param>
	/// <returns>選択結果。</returns>
	public static ThumbnailDisplaySelection Select(
		string smallUri,
		string? largeUri,
		int smallThumbnailSize,
		int displayPhysicalPixels,
		int? sourceWidth,
		int? sourceHeight,
		bool forceSmall = false,
		int? largeThumbnailSize = null) {
		var effectiveSmallSize = smallThumbnailSize > 0 ? smallThumbnailSize : DefaultSmallThumbnailSize;
		var useLarge = !forceSmall && !string.IsNullOrEmpty(largeUri) && displayPhysicalPixels > effectiveSmallSize;
		var selectedUri = useLarge ? largeUri! : smallUri;

		var (decodeWidth, decodeHeight) = useLarge
			? ResolveLargeDecodeSize(displayPhysicalPixels, sourceWidth, sourceHeight, largeThumbnailSize)
			: ResolveSmallDecodeSize(effectiveSmallSize, sourceWidth, sourceHeight);

		return new(selectedUri, useLarge, decodeWidth, decodeHeight);
	}

	/// <summary>
	/// 拡大しない設定のときに、サムネイルを表示する大きさの上限（DIP）を求めます。元の 1 ピクセルを画面の 1 ピクセルで表示する大きさです。
	/// </summary>
	/// <param name="mediaType">メディアの種類。</param>
	/// <param name="sourceWidth">元メディアの幅（不明時は null または 0 以下）。</param>
	/// <param name="sourceHeight">元メディアの高さ（不明時は null または 0 以下）。</param>
	/// <param name="rasterizationScale">ディスプレイの拡大率（例: 100% は 1.0、150% は 1.5）。</param>
	/// <returns>幅と高さの上限。元の大きさが不明な場合と、画像・動画以外の場合は上限なし（<see cref="double.PositiveInfinity"/>）。</returns>
	/// <remarks>
	/// PDF の大きさはピクセル数ではなく、アーカイブとフォルダグループのサムネイルは中のファイルを代表として見せるものなので、対象にしません。
	/// </remarks>
	public static (double Width, double Height) GetOriginalDisplaySize(MediaType mediaType, double? sourceWidth, double? sourceHeight, double rasterizationScale) {
		if (mediaType is not (MediaType.Image or MediaType.Video)
			|| sourceWidth is not > 0 || sourceHeight is not > 0) {
			return (double.PositiveInfinity, double.PositiveInfinity);
		}
		var scale = GetOriginalScale(rasterizationScale);
		return (sourceWidth.Value * scale, sourceHeight.Value * scale);
	}

	/// <summary>
	/// 元の 1 ピクセルを画面の 1 ピクセルで表示するときの、1 ピクセルあたりの大きさ（DIP）を求めます。
	/// </summary>
	/// <param name="rasterizationScale">ディスプレイの拡大率（例: 100% は 1.0、150% は 1.5）。</param>
	/// <returns>1 ピクセルあたりの大きさ（DIP）。拡大率が 0 以下または非有限値の場合は 1。</returns>
	public static double GetOriginalScale(double rasterizationScale) {
		return double.IsFinite(rasterizationScale) && rasterizationScale > 0 ? 1 / rasterizationScale : 1;
	}

	private static (int Width, int Height) ResolveLargeDecodeSize(int displayPhysicalPixels, int? sourceWidth, int? sourceHeight, int? largeThumbnailSize) {
		var bucketPx = RoundUpBucket(displayPhysicalPixels, DecodeBucketStep);
		if (largeThumbnailSize is > 0) {
			var effectiveMax = sourceWidth is > 0 && sourceHeight is > 0
				? Math.Min(Math.Max(sourceWidth.Value, sourceHeight.Value), largeThumbnailSize.Value)
				: largeThumbnailSize.Value;
			if (effectiveMax <= bucketPx) {
				return (0, 0);
			}
		}

		if (sourceWidth is > 0 && sourceHeight is > 0) {
			if (Math.Max(sourceWidth.Value, sourceHeight.Value) <= bucketPx) {
				return (0, 0);
			}
			return sourceWidth.Value >= sourceHeight.Value
				? (bucketPx, 0)
				: (0, bucketPx);
		}
		return (bucketPx, 0);
	}

	private static (int Width, int Height) ResolveSmallDecodeSize(int effectiveSmallSize, int? sourceWidth, int? sourceHeight) {
		if (sourceWidth is > 0 && sourceHeight is > 0) {
			if (Math.Max(sourceWidth.Value, sourceHeight.Value) <= effectiveSmallSize) {
				return (0, 0);
			}
			return sourceWidth.Value >= sourceHeight.Value
				? (effectiveSmallSize, 0)
				: (0, effectiveSmallSize);
		}
		return (0, 0);
	}

	private static int RoundUpBucket(int pixels, int step) {
		var clamped = Math.Max(1, pixels);
		return (clamped + step - 1) / step * step;
	}
}