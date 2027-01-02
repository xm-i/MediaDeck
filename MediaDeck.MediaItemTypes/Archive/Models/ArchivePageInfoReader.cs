using System.IO;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Image.Utils;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブ内の画像の内容から、ページの情報を読み取るクラス。
/// </summary>
public static class ArchivePageInfoReader {
	/// <summary>
	/// ページの情報を読み取ります。対応していない形式や壊れた画像では、読み取れた項目だけを返します。
	/// </summary>
	/// <param name="entryName">アーカイブ内のエントリ名。</param>
	/// <param name="content">画像の内容。表示用に変換する前のものを渡します。</param>
	/// <returns>ページの情報。</returns>
	public static PreviewPageInfo Read(string entryName, byte[] content) {
		ArgumentNullException.ThrowIfNull(entryName);
		ArgumentNullException.ThrowIfNull(content);

		var (metadataSize, metadata) = ReadMetadata(content);
		// RAW の中身は TIFF と判定され、先頭にある小さなプレビューの大きさになることがあるため、RAW として読んだ大きさを優先する
		var size = RawImageFile.TryReadSize(content, entryName) ?? metadataSize ?? ReadSize(content, entryName);
		ComparableSize? resolution = size is { } value ? new ComparableSize(value.Width, value.Height) : null;
		return new PreviewPageInfo(ArchiveFileReader.GetFileName(entryName), content.Length, resolution, metadata);
	}

	/// <summary>
	/// メタデータと、そこから分かる画像の大きさを読み取ります。
	/// </summary>
	/// <param name="content">画像の内容。</param>
	/// <returns>大きさ（分からない場合は <c>null</c>）とメタデータ（読み取れない場合は空）。</returns>
	private static ((int Width, int Height)? Size, MediaMetadata Metadata) ReadMetadata(byte[] content) {
		try {
			using var stream = new MemoryStream(content, writable: false);
			using var image = ImageMetadataFactory.Create(stream);
			return (ToValidSize(image.Width, image.Height), image.CreateMetadata());
		} catch (Exception) {
			// TGA のようにメタデータの読み取りに対応していない形式か、壊れた画像。読み取れる項目だけを表示する
			return (null, new MediaMetadata());
		}
	}

	/// <summary>
	/// メタデータから分からなかった画像の大きさを、ImageMagick で読み取ります。
	/// </summary>
	/// <param name="content">画像の内容。</param>
	/// <param name="entryName">アーカイブ内のエントリ名。</param>
	/// <returns>大きさ。読み取れない場合は <c>null</c>。</returns>
	private static (int Width, int Height)? ReadSize(byte[] content, string entryName) {
		try {
			using var stream = new MemoryStream(content, writable: false);
			var (width, height) = ImageFileReader.ReadSize(stream, entryName);
			return ToValidSize(width, height);
		} catch (Exception) {
			// 画像として読めない
			return null;
		}
	}

	/// <summary>
	/// 幅と高さがどちらも正の場合だけ、大きさとして返します。
	/// </summary>
	/// <param name="width">幅。</param>
	/// <param name="height">高さ。</param>
	/// <returns>大きさ。どちらかが 0 以下の場合は <c>null</c>。</returns>
	private static (int Width, int Height)? ToValidSize(int width, int height) {
		return width > 0 && height > 0 ? (width, height) : null;
	}
}