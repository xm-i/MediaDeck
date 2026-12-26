using System.IO;

using MediaDeck.MediaItemTypes.Image.Utils.Formats;

using MetadataExtractor.Util;

namespace MediaDeck.MediaItemTypes.Image.Utils;

/// <summary>
/// 画像メタデータクラス
/// </summary>
public static class ImageMetadataFactory {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public static IImage Create(Stream stream) {
		return FileTypeDetector.DetectFileType(stream) switch {
			FileType.Jpeg => new Jpeg(stream),
			// RAW の多くは中身が TIFF の入れ物になっている（NEF・ARW・PEF などは TIFF と判定される）
			FileType.Tiff or FileType.Arw or FileType.Cr2 or FileType.Dng or FileType.Kdc or FileType.Nef or FileType.Orf or FileType.Pef or FileType.Rw2 or FileType.Srw or FileType.ThreeFR => new Tiff(stream),
			FileType.Psd => new Psd(stream),
			FileType.Png => new Png(stream),
			FileType.Bmp => new Bmp(stream),
			FileType.Gif => new Gif(stream),
			FileType.Ico => new Ico(stream),
			FileType.Pcx => new Pcx(stream),
			FileType.Riff => new Riff(stream),
			FileType.Raf => new Raf(stream),
			FileType.QuickTime => throw new ArgumentException("Unsupported file format."),
			FileType.Netpbm => new Netpbm(stream),
			// AVIF は HEIF と同じ入れ物を使う
			FileType.Heif or FileType.Avif => new Heif(stream),
			FileType.Unknown => throw new NotImplementedException(),
			FileType.Wav => throw new NotImplementedException(),
			FileType.Avi => throw new NotImplementedException(),
			FileType.WebP => new WebP(stream),
			FileType.Crw => throw new NotImplementedException(),
			FileType.Crx => new Cr3(stream),
			FileType.Eps => throw new NotImplementedException(),
			FileType.Tga => throw new NotImplementedException(),
			FileType.Mp3 => throw new NotImplementedException(),
			FileType.Mp4 => throw new NotImplementedException(),
			_ => throw new ArgumentOutOfRangeException(nameof(stream), "Unsupported file format.")
		};
	}
}