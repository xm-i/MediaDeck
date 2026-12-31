namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// リポジトリの種類
/// </summary>
public enum RepositoryType {
	/// <summary>
	/// フォルダリポジトリ
	/// </summary>
	Folder,

	/// <summary>
	/// アルバムリポジトリ
	/// </summary>
	Album,

	/// <summary>
	/// タグリポジトリ
	/// </summary>
	Tag,

	/// <summary>
	/// 閲覧履歴
	/// </summary>
	History,

	/// <summary>
	/// 場所（住所）リポジトリ
	/// </summary>
	Address
}