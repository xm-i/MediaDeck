using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Jpeg;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Jpegメタデータ取得クラス
/// </summary>
public class Jpeg : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Jpeg(Stream stream) : base(stream, JpegMetadataReader.ReadMetadata(stream)) {
		var d = this.Directories.OfType<JpegDirectory>().First();
		(this.Width, this.Height) = this.ToDisplaySize(d.GetInt32(JpegDirectory.TagImageWidth), d.GetInt32(JpegDirectory.TagImageHeight));
	}
}