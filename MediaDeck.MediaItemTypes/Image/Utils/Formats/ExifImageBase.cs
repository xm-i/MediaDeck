using System.Collections.Generic;
using System.IO;

using MediaDeck.Composition.Tables.Metadata;

using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// EXIF を持つ画像フォーマットの基底クラス。画像の向きと位置情報を EXIF から読み取る。
/// </summary>
public abstract class ExifImageBase : ImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	/// <param name="directories">読み取ったメタデータ</param>
	protected ExifImageBase(Stream stream, IReadOnlyList<MetadataExtractor.Directory> directories) : base(stream) {
		this.Directories = directories;

		var ifd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
		if (ifd0 != null && ifd0.TryGetUInt16(ExifDirectoryBase.TagOrientation, out var orientation)) {
			this.Orientation = orientation;
		}

		var gps = directories.OfType<GpsDirectory>().FirstOrDefault();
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

	/// <summary>
	/// 読み取ったメタデータ
	/// </summary>
	protected IReadOnlyList<MetadataExtractor.Directory> Directories {
		get;
	}

	/// <summary>
	/// 記録されている幅と高さを、EXIF の画像方向に合わせて、表示したときの幅と高さに直します。
	/// </summary>
	/// <param name="width">記録されている幅</param>
	/// <param name="height">記録されている高さ</param>
	/// <returns>表示したときの幅と高さ</returns>
	protected (int Width, int Height) ToDisplaySize(int width, int height) {
		// EXIF の画像方向が 5〜8 の画像は、90 度または 270 度回転して表示される
		return this.Orientation is >= 5 and <= 8 ? (height, width) : (width, height);
	}

	/// <inheritdoc/>
	public override MediaMetadata CreateMetadata() {
		return this.CreateMetadata(this.Directories);
	}
}