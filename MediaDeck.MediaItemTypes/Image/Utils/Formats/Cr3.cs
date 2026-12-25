using System.IO;

using MetadataExtractor.Formats.QuickTime;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Cr3（キヤノンの RAW）メタデータ取得クラス
/// </summary>
/// <remarks>
/// 幅と高さは取得しない（0 のまま）。<see cref="Base.Models.RawImageFile"/> で取得する。
/// </remarks>
public class Cr3 : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Cr3(Stream stream) : base(stream, QuickTimeMetadataReader.ReadMetadata(stream)) { }
}