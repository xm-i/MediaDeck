namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// 現在の検索条件をスマートアルバムとして保存した処理の結果を表します。
/// </summary>
public enum SmartAlbumSaveResult {
	/// <summary>
	/// スマートアルバムを新規作成しました。
	/// </summary>
	Created,

	/// <summary>
	/// 保存できる検索条件がないため保存しませんでした。
	/// </summary>
	NoConditions,

	/// <summary>
	/// 同じパスのアルバムが既に存在するため保存できませんでした。
	/// </summary>
	DuplicatePath,
}