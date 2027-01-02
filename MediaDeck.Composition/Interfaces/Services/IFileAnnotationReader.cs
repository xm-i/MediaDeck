using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// ほかのソフトがファイルに書き込んだ評価とキーワードを読み取るサービスインターフェース。ファイルは書き換えません。
/// </summary>
public interface IFileAnnotationReader {
	/// <summary>
	/// 評価とキーワードを読み取ります。
	/// 横に置かれた .xmp ファイルの内容を優先し、そこにない項目を画像の中の内容（XMP、なければ IPTC）で補います。
	/// </summary>
	/// <param name="filePath">対象のファイルのパス</param>
	/// <param name="mediaType">メディア種別。画像以外は .xmp ファイルだけを読む</param>
	/// <returns>読み取った内容</returns>
	public FileAnnotations Read(string filePath, MediaType mediaType);
}