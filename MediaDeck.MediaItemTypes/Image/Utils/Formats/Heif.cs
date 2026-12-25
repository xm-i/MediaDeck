using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Heif;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Heifメタデータ取得クラス
/// </summary>
public class Heif : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Heif(Stream stream) : base(stream, HeifMetadataReader.ReadMetadata(stream)) {
		var d = this.Directories.OfType<HeicImagePropertiesDirectory>().First();
		var width = d.GetInt32(HeicImagePropertiesDirectory.TagImageWidth);
		var height = d.GetInt32(HeicImagePropertiesDirectory.TagImageHeight);
		// HEIF の表示の向きは、EXIF の画像方向ではなく、画像自体の回転情報（0・90・180・270 度）で決まる
		var isSideways = d.TryGetInt32(HeicImagePropertiesDirectory.TagRotation, out var rotation) && rotation % 180 != 0;
		(this.Width, this.Height) = isSideways ? (height, width) : (width, height);
	}
}