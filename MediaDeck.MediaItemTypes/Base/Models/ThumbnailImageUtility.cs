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
		mi.AutoOrient();
		mi.Thumbnail(width, height);
		return ToJpegBytes(mi);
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
		using var fileFs = File.OpenRead(filePath);
		using var mi = new MagickImage(fileFs);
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

	private static byte[] ToJpegBytes(IMagickImage<ushort> image) {
		using var ms = new MemoryStream();
		image.Format = MagickFormat.Jpg;
		image.Write(ms);
		return ms.ToArray();
	}
}