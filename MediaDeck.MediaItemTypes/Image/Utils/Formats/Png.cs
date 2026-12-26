using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Png;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Pngメタデータ取得クラス
/// </summary>
public class Png : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Png(Stream stream) : base(stream, PngMetadataReader.ReadMetadata(stream)) {
		var d = this.Directories.OfType<PngDirectory>().First();
		(this.Width, this.Height) = this.ToDisplaySize(d.GetInt32(PngDirectory.TagImageWidth), d.GetInt32(PngDirectory.TagImageHeight));
	}
}