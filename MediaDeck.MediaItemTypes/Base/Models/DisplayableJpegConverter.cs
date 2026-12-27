using System.IO;
using ImageMagick;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// Windows やブラウザが標準で表示できない形式の画像（HEIC / PSD / TIFF / TGA 等）を、表示用の JPEG に変換するユーティリティです。
/// </summary>
public static class DisplayableJpegConverter {
	/// <summary>
	/// 変換後の画像の長辺の上限（px）。画面での表示に十分な大きさに抑え、変換時間とデータの大きさを減らす
	/// </summary>
	public const uint MaxLongEdge = 4096;

	/// <summary>
	/// 変換後の JPEG の品質
	/// </summary>
	private const uint JpegQuality = 90;

	/// <summary>
	/// メモリー上の画像を、表示用の JPEG に変換します。
	/// </summary>
	/// <param name="content">元の画像の内容。</param>
	/// <param name="fileName">元の画像のファイル名。中身から判定できない形式（TGA・ICO など）を拡張子で判定するために使います。</param>
	/// <returns>変換した画像の内容。</returns>
	public static byte[] Convert(byte[] content, string fileName) {
		ArgumentNullException.ThrowIfNull(content);
		using var stream = new MemoryStream(content, writable: false);
		using var image = ImageFileReader.Read(stream, fileName);
		Prepare(image);
		return image.ToByteArray();
	}

	/// <summary>
	/// 画像を、向きを直して大きすぎる場合は縮め、JPEG で書き出すように設定します。
	/// </summary>
	/// <param name="image">画像。</param>
	public static void Prepare(MagickImage image) {
		ArgumentNullException.ThrowIfNull(image);
		image.AutoOrient();
		image.Resize(new MagickGeometry(MaxLongEdge, MaxLongEdge) {
			Greater = true
		});
		ThumbnailImageUtility.NormalizeColorsForJpeg(image);
		image.Quality = JpegQuality;
		image.Format = MagickFormat.Jpg;
	}
}