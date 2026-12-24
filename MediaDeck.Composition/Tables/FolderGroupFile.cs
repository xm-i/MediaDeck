namespace MediaDeck.Composition.Tables;

/// <summary>
/// フォルダグループテーブル
/// </summary>
public class FolderGroupFile {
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
	/// サムネイルに使ったフォルダ内のアイテムのパス（フォルダグループのフォルダからの相対パス）。
	/// フォルダグループ自体を移動・名前変更してもずれないよう、相対パスで持ちます。
	/// 外部の画像をサムネイルにした場合や、記録する前に登録したフォルダグループでは <c>null</c>。
	/// </summary>
	public string? ThumbnailItemPath {
		get;
		set;
	}
}