using System.Collections.Generic;
using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Ico;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Icoメタデータ取得クラス
/// </summary>
public class Ico : ImageBase {
	private readonly IReadOnlyList<MetadataExtractor.Directory> _reader;

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Ico(Stream stream) : base(stream) {
		this._reader = IcoMetadataReader.ReadMetadata(stream);
		var d = this._reader.First(x => x is IcoDirectory);
		this.Width = d.GetInt32(IcoDirectory.TagImageWidth);
		this.Height = d.GetInt32(IcoDirectory.TagImageHeight);
	}

	public override Composition.Tables.Metadata.MediaMetadata CreateMetadata() {
		return base.CreateMetadata(this._reader);
	}
}