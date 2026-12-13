using System.IO;

using MediaDeck.Composition.Tables.Metadata;

using MetadataExtractor;
using MetadataExtractor.Formats.Netpbm;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Netpbmメタデータ取得クラス
/// </summary>
public class Netpbm : ImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Netpbm(Stream stream) : base(stream) {
		var d = NetpbmMetadataReader.ReadMetadata(stream);
		this.Width = d.GetInt32(NetpbmHeaderDirectory.TagWidth);
		this.Height = d.GetInt32(NetpbmHeaderDirectory.TagHeight);
	}

	public override MediaMetadata CreateMetadata() {
		return new MediaMetadata();
	}
}