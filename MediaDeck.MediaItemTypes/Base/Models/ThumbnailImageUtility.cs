using System.IO;
using ImageMagick;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// サムネイル画像の生成・リサイズ処理を提供するユーティリティクラス。
/// </summary>
public static class ThumbnailImageUtility {
	/// <summary>
	/// ソースストリームから 1 回のデコードで小さいサムネイルおよび（指定時）大きいサムネイルを JPEG 形式で生成します。
	/// </summary>
	/// <param name="sourceStream">入力画像ストリーム。</param>
	/// <param name="smallSize">小さいサムネイルの長辺サイズ。</param>
	/// <param name="largeMaxSize">大きいサムネイルの長辺上限サイズ。生成しない場合は null。</param>
	/// <returns>生成結果。</returns>
	public static ThumbnailGenerationResult CreateThumbnailsFromStream(Stream sourceStream, uint smallSize, uint? largeMaxSize) {
		return ExecuteWithSeekableStream(sourceStream, seekable => CreateThumbnailsFromSeekableStream(seekable, smallSize, largeMaxSize));
	}

	/// <summary>
	/// ストリームから指定幅・高さのサムネイルを JPEG 形式で生成します。
	/// </summary>
	/// <param name="sourceStream">入力画像ストリーム。</param>
	/// <param name="width">ターゲット幅。</param>
	/// <param name="height">ターゲット高さ。</param>
	/// <returns>生成された JPEG バイト配列。</returns>
	public static byte[] CreateThumbnailFromStream(Stream sourceStream, uint width, uint height) {
		return ExecuteWithSeekableStream(sourceStream, seekable => CreateThumbnailFromSeekableStream(seekable, width, height));
	}

	private static T ExecuteWithSeekableStream<T>(Stream sourceStream, Func<Stream, T> action) {
		if (sourceStream.CanSeek) {
			return action(sourceStream);
		}
		using var buffered = new MemoryStream();
		sourceStream.CopyTo(buffered);
		buffered.Position = 0;
		return action(buffered);
	}

	private static byte[] CreateThumbnailFromSeekableStream(Stream seekableStream, uint width, uint height) {
		using var mi = new MagickImage(seekableStream);
		return CreateThumbnail(mi, width, height);
	}

	/// <summary>
	/// 読み込んだ画像から、指定した枠に収まる JPEG のサムネイルを生成します。
	/// </summary>
	/// <param name="source">元の画像（縮小したものに置き換わる）。</param>
	/// <param name="width">幅の上限。</param>
	/// <param name="height">高さの上限。</param>
	/// <returns>JPEG 形式のサムネイル。</returns>
	public static byte[] CreateThumbnail(MagickImage source, uint width, uint height) {
		source.AutoOrient();
		source.Thumbnail(width, height);
		return ToJpegBytes(source);
	}

	private static ThumbnailGenerationResult CreateThumbnailsFromSeekableStream(Stream seekableStream, uint smallSize, uint? largeMaxSize) {
		using var mi = new MagickImage(seekableStream);
		mi.AutoOrient();

		if (largeMaxSize is not { } largeSize) {
			mi.Thumbnail(smallSize, smallSize);
			return new(ToJpegBytes(mi), null);
		}

		if (largeSize >= smallSize) {
			mi.Thumbnail(new MagickGeometry(largeSize, largeSize) { Greater = true });
			var largeBytes = ToJpegBytes(mi);
			mi.Thumbnail(smallSize, smallSize);
			var smallBytes = ToJpegBytes(mi);
			return new(smallBytes, largeBytes);
		}

		using var largeImage = mi.Clone();
		largeImage.Thumbnail(new MagickGeometry(largeSize, largeSize) { Greater = true });
		var separateLargeBytes = ToJpegBytes(largeImage);

		mi.Thumbnail(smallSize, smallSize);
		var separateSmallBytes = ToJpegBytes(mi);
		return new(separateSmallBytes, separateLargeBytes);
	}

	/// <summary>
	/// バイト配列から小さいサムネイルおよび（指定時）大きいサムネイルを JPEG 形式で生成します。
	/// </summary>
	/// <param name="sourceBytes">入力画像のバイト配列。</param>
	/// <param name="smallSize">小さいサムネイルの長辺サイズ。</param>
	/// <param name="largeMaxSize">大きいサムネイルの長辺上限サイズ。生成しない場合は null。</param>
	/// <returns>生成結果。</returns>
	public static ThumbnailGenerationResult CreateThumbnailsFromBytes(byte[] sourceBytes, uint smallSize, uint? largeMaxSize) {
		using var ms = new MemoryStream(sourceBytes);
		return CreateThumbnailsFromStream(ms, smallSize, largeMaxSize);
	}

	/// <summary>
	/// 画像ファイルから長辺上限付きの大きいサムネイルを JPEG 形式で生成します。
	/// </summary>
	/// <param name="filePath">入力画像ファイルパス。</param>
	/// <param name="maxSize">長辺上限サイズ。</param>
	/// <returns>生成された JPEG バイト配列。</returns>
	public static byte[] CreateLargeThumbnailFromFile(string filePath, uint maxSize) {
		using var mi = ImageFileReader.Open(filePath, maxSize);
		mi.AutoOrient();
		mi.Thumbnail(new MagickGeometry(maxSize, maxSize) { Greater = true });
		return ToJpegBytes(mi);
	}

	/// <summary>
	/// バイト配列から長辺上限付きの大きいサムネイルを JPEG 形式で生成します。
	/// </summary>
	/// <param name="sourceBytes">入力画像のバイト配列。</param>
	/// <param name="maxSize">長辺上限サイズ。</param>
	/// <returns>生成された JPEG バイト配列。</returns>
	public static byte[] CreateLargeThumbnailFromBytes(byte[] sourceBytes, uint maxSize) {
		using var input = new MemoryStream(sourceBytes);
		using var mi = new MagickImage(input);
		mi.AutoOrient();
		mi.Thumbnail(new MagickGeometry(maxSize, maxSize) { Greater = true });
		return ToJpegBytes(mi);
	}

	/// <summary>
	/// 画像の色を、JPEG で画面に表示できるものに揃えます。
	/// 透明な部分は白で塗り、印刷用の CMYK の画像は sRGB に変換します。
	/// </summary>
	/// <remarks>
	/// JPEG は透明を記録できず、そのまま書き出すと透明な部分がたいてい黒になり、黒い線の図が見えなくなります。
	/// CMYK のまま書き出すと、500 KB ほどある印刷用のカラープロファイルがサムネイル 1 枚ごとに付きます。
	/// </remarks>
	/// <param name="image">画像。変換の時間を抑えるため、縮小したあとに渡してください。</param>
	public static void NormalizeColorsForJpeg(IMagickImage<ushort> image) {
		ArgumentNullException.ThrowIfNull(image);
		if (image.ColorSpace == ColorSpace.CMYK) {
			// カラープロファイルがない場合は変換されずに false が返るため、一般的な計算式で変換する
			if (image.TransformColorSpace(ColorProfiles.SRGB)) {
				image.RemoveProfile("icc");
			} else {
				image.ColorSpace = ColorSpace.sRGB;
			}
		}
		if (image.HasAlpha) {
			image.BackgroundColor = MagickColors.White;
			image.Alpha(AlphaAction.Remove);
		}
	}

	private static byte[] ToJpegBytes(IMagickImage<ushort> image) {
		NormalizeColorsForJpeg(image);
		using var ms = new MemoryStream();
		image.Format = MagickFormat.Jpg;
		image.Write(ms);
		return ms.ToArray();
	}
}