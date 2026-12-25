using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Jpeg;
using MetadataExtractor.Formats.Raf;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Rafメタデータ取得クラス
/// </summary>
/// <remarks>
/// 幅と高さは、埋め込まれたプレビューのもの。RAW 本体の幅と高さは <see cref="Base.Models.RawImageFile"/> で取得する。
/// </remarks>
public class Raf : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Raf(Stream stream) : base(stream, RafMetadataReader.ReadMetadata(stream)) {
		var d = this.Directories.OfType<JpegDirectory>().First();
		(this.Width, this.Height) = this.ToDisplaySize(d.GetInt32(JpegDirectory.TagImageWidth), d.GetInt32(JpegDirectory.TagImageHeight));
	}
}