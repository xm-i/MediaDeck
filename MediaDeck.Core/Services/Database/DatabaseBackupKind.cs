namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースのバックアップが作られたきっかけ。
/// </summary>
public enum DatabaseBackupKind {
	/// <summary>
	/// データベースの構造を更新する前に、自動で作られたもの。
	/// </summary>
	BeforeUpdate,

	/// <summary>
	/// メンテナンス画面のボタンで作られたもの。
	/// </summary>
	Manual,

	/// <summary>
	/// バックアップから復元する前に、復元前のデータベースを自動で残したもの。
	/// </summary>
	BeforeRestore
}