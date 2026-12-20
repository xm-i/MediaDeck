namespace MediaDeck.Composition.Tables;

/// <summary>
/// アーカイブファイルテーブル
/// </summary>
public class ArchiveFile {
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
	/// サムネイルに使ったアーカイブの中の画像のエントリ名。
	/// 並び順が変わってもずれないよう、番号ではなくエントリ名で持ちます。
	/// 外部の画像をサムネイルにした場合や、記録する前に登録したアーカイブでは <c>null</c>。
	/// </summary>
	public string? ThumbnailEntry {
		get;
		set;
	}
}