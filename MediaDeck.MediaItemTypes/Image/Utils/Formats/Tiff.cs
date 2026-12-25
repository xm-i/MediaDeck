using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Tiff;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Tiffメタデータ取得クラス。中身が TIFF の入れ物になっている RAW（CR2・NEF・ARW・DNG・ORF・RW2・PEF など）にも使う。
/// </summary>
/// <remarks>
/// RAW の幅と高さは機種ごとに記録のしかたが違い、正しくないことがあるため、<see cref="Base.Models.RawImageFile"/> で取得する。
/// </remarks>
public class Tiff : ExifImageBase {
	/// <summary>
	/// NewSubfileType のうち、縮小画像であることを表すビット
	/// </summary>
	private const int ReducedImageFlag = 1;

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Tiff(Stream stream) : base(stream, TiffMetadataReader.ReadMetadata(stream)) {
		// 複数の画像が入っている場合は、縮小画像を除いた最初のものを本体とみなす。幅と高さが分からない場合は 0 のままにする
		foreach (var d in this.Directories.OfType<ExifDirectoryBase>()) {
			if (d.TryGetInt32(ExifDirectoryBase.TagNewSubfileType, out var type) && (type & ReducedImageFlag) != 0) {
				continue;
			}
			if (d.TryGetInt32(ExifDirectoryBase.TagImageWidth, out var width) && d.TryGetInt32(ExifDirectoryBase.TagImageHeight, out var height)) {
				(this.Width, this.Height) = this.ToDisplaySize(width, height);
				break;
			}
		}
	}
}