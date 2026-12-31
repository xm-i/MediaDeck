namespace MediaDeck.Composition.Enum;

/// <summary>
/// カスタムプロパティの入力欄を、値がなくても表示するメディアの種類。DB に数値で保存するため、一度公開した値は変えない。
/// </summary>
/// <remarks>
/// <see cref="MediaType"/> の値は 1 つずつのビットになっていないため、別に決める。種類を増やすときは、使っていない次のビットを割り当てる。
/// </remarks>
[Flags]
public enum CustomPropertyInputMediaTypes {
	/// <summary>どの種類でも、値がなければ表示しない</summary>
	None = 0,

	/// <summary>画像</summary>
	Image = 1,

	/// <summary>動画</summary>
	Video = 2,

	/// <summary>PDF</summary>
	Pdf = 4,

	/// <summary>アーカイブ</summary>
	Archive = 8,

	/// <summary>フォルダグループ</summary>
	FolderGroup = 16
}