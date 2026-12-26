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
		// 大きさの違う画像が入っているため、サムネイルと同じく最も大きいものの大きさにする
		(this.Width, this.Height) = this._reader.OfType<IcoDirectory>()
			.Select(x => (Width: ToPixels(x.GetInt32(IcoDirectory.TagImageWidth)), Height: ToPixels(x.GetInt32(IcoDirectory.TagImageHeight))))
			.MaxBy(x => x.Width * x.Height);
	}

	/// <summary>
	/// アイコンに記録された幅または高さを、ピクセル数に直します。
	/// </summary>
	/// <param name="value">記録された値。1 バイトに収まらない 256 は 0 と記録される</param>
	/// <returns>ピクセル数</returns>
	private static int ToPixels(int value) {
		return value == 0 ? 256 : value;
	}

	/// <inheritdoc />
	public override Composition.Tables.Metadata.MediaMetadata CreateMetadata() {
		return base.CreateMetadata(this._reader);
	}
}