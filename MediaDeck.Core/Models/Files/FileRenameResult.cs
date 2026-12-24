namespace MediaDeck.Core.Models.Files;

/// <summary>
/// ファイル名の変更結果。
/// </summary>
public enum FileRenameResult {
	/// <summary>変更した。</summary>
	Success,

	/// <summary>名前が変わっていない。</summary>
	Unchanged,

	/// <summary>使えない名前。</summary>
	InvalidName,

	/// <summary>同じ名前のファイルがすでにある。</summary>
	AlreadyExists,

	/// <summary>ファイルは無いが、同じパスの登録が DB に残っている。</summary>
	AlreadyRegistered,

	/// <summary>元のファイルが見つからない。</summary>
	SourceNotFound,

	/// <summary>変更に失敗した（使用中など）。</summary>
	Failed,
}