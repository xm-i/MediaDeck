using System.IO;
using ImageMagick;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 画像ファイルを、縮小や変換のために読み込むクラス。
/// </summary>
public static class ImageFileReader {
	/// <summary>
	/// 画像ファイルを読み込みます。RAW ファイルは、必要な大きさを満たす埋め込みプレビューがあれば現像せずにそれを使います。
	/// </summary>
	/// <param name="filePath">画像ファイルのパス。</param>
	/// <param name="requiredLongSide">必要な長辺の大きさ。</param>
	/// <returns>読み込んだ画像。向きは直していないため、縮小や変換の前に <see cref="IMagickImage.AutoOrient"/> を呼び出してください。</returns>
	public static MagickImage Open(string filePath, uint requiredLongSide) {
		if (RawImageFile.TryOpen(filePath) is { } rawImage) {
			return rawImage.CreateImage(requiredLongSide);
		}
		using var stream = File.OpenRead(filePath);
		return new MagickImage(stream);
	}
}