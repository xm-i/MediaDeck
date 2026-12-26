using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.WebP;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// WebPメタデータ取得クラス
/// </summary>
public class WebP : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public WebP(Stream stream) : base(stream, WebPMetadataReader.ReadMetadata(stream)) {
		var d = this.Directories.OfType<WebPDirectory>().First();
		(this.Width, this.Height) = this.ToDisplaySize(d.GetInt32(WebPDirectory.TagImageWidth), d.GetInt32(WebPDirectory.TagImageHeight));
	}
}