using System.Collections.Generic;
using System.IO;

using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Jpeg;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Jpegメタデータ取得クラス
/// </summary>
public class Jpeg : ImageBase {
	private readonly IReadOnlyList<MetadataExtractor.Directory> _reader;

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Jpeg(Stream stream) : base(stream) {
		this._reader = JpegMetadataReader.ReadMetadata(stream);
		var d = this._reader.First(x => x is JpegDirectory);
		var gps = this._reader.FirstOrDefault(x => x is GpsDirectory);
		var ifd0 = this._reader.FirstOrDefault(x => x is ExifDirectoryBase);
		if (ifd0 != null && ifd0.TryGetUInt16(ExifDirectoryBase.TagOrientation, out var orientation)) {
			this.Orientation = orientation;
		}

		var width = d.GetInt32(JpegDirectory.TagImageWidth);
		var height = d.GetInt32(JpegDirectory.TagImageHeight);
		// EXIF の画像方向が 5〜8 の画像は、90 度または 270 度回転して表示される
		(this.Width, this.Height) = this.Orientation is >= 5 and <= 8 ? (height, width) : (width, height);

		if (gps != null) {
			this.Latitude = gps.GetRationalArray(GpsDirectory.TagLatitude);
			this.Longitude = gps.GetRationalArray(GpsDirectory.TagLongitude);
			this.LatitudeRef = gps.GetString(GpsDirectory.TagLatitudeRef);
			this.LongitudeRef = gps.GetString(GpsDirectory.TagLongitudeRef);
			if (gps.TryGetRational(GpsDirectory.TagAltitude, out var r)) {
				this.Altitude = r;
			}
			if (gps.TryGetByte(GpsDirectory.TagAltitudeRef, out var b)) {
				this.AltitudeRef = b;
			}
		}
	}

	public override Composition.Tables.Metadata.MediaMetadata CreateMetadata() {
		return base.CreateMetadata(this._reader);
	}
}