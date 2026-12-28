namespace MediaDeck.Core.Models.FolderManager;

/// <summary>
/// 除外するフォルダーを追加した結果。
/// </summary>
public enum AddExcludedFolderResult {
	/// <summary>追加した</summary>
	Added,

	/// <summary>登録フォルダーの中のサブフォルダーではないため、追加しなかった</summary>
	NotSubfolder,

	/// <summary>すでに除外されているため、追加しなかった</summary>
	AlreadyExcluded,
}