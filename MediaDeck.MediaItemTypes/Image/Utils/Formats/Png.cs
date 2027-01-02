using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Unicode;

using MediaDeck.Composition.Tables.Metadata;

using MetadataExtractor;
using MetadataExtractor.Formats.Png;

namespace MediaDeck.MediaItemTypes.Image.Utils.Formats;

/// <summary>
/// Pngメタデータ取得クラス
/// </summary>
public class Png : ExifImageBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="stream">画像ファイルストリーム</param>
	public Png(Stream stream) : base(stream, PngMetadataReader.ReadMetadata(stream)) {
		var d = this.Directories.OfType<PngDirectory>().First();
		(this.Width, this.Height) = this.ToDisplaySize(d.GetInt32(PngDirectory.TagImageWidth), d.GetInt32(PngDirectory.TagImageHeight));
	}

	/// <inheritdoc/>
	/// <remarks>
	/// テキストチャンク（tEXt / zTXt / iTXt）は、キーごとに <c>PNG-tEXt/parameters</c> のような項目に分ける。
	/// </remarks>
	protected override IEnumerable<MediaMetadataEntry> CreateEntries(MetadataExtractor.Directory directory, Tag tag) {
		if (directory is not PngDirectory || tag.Type != PngDirectory.TagTextualData || directory.GetObject(tag.Type) is not IEnumerable<MetadataExtractor.KeyValuePair> pairs) {
			return base.CreateEntries(directory, tag);
		}
		return pairs.Select(pair => {
			var key = pair.Key.Trim();
			return new MediaMetadataEntry {
				// キーのない壊れたチャンクでも、値は探せるように残す
				Key = $"{directory.Name}/{(key.Length > 0 ? key : tag.Name)}",
				Value = DecodeText(pair.Value),
			};
		});
	}

	/// <summary>
	/// テキストチャンクの値を文字列にします。
	/// </summary>
	/// <remarks>
	/// tEXt と zTXt は Latin-1 と決められているが、画像生成ソフトなどは UTF-8 で書き込むため、UTF-8 として正しければ UTF-8 として読む。
	/// iTXt は、はじめから UTF-8 として読み込まれている。
	/// </remarks>
	/// <param name="value">値</param>
	/// <returns>文字列</returns>
	private static string DecodeText(StringValue value) {
		return Utf8.IsValid(value.Bytes) ? Encoding.UTF8.GetString(value.Bytes) : value.ToString(value.Encoding ?? Encoding.Latin1);
	}
}