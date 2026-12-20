namespace MediaDeck.Composition.Tables;

/// <summary>
/// PDF ファイルテーブル
/// </summary>
public class PdfFile {
	/// <summary>
	/// メディアアイテムID
	/// </summary>
	public long MediaItemId {
		get;
		set;
	}

	/// <summary>
	/// メディアアイテム
	/// </summary>
	public MediaItem MediaItem {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// サムネイルに使ったページの番号（1 始まり）。
	/// 外部の画像をサムネイルにした場合や、記録する前に登録した PDF では <c>null</c>。
	/// </summary>
	public int? ThumbnailPage {
		get;
		set;
	}
}