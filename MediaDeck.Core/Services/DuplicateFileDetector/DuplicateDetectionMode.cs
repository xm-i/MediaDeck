namespace MediaDeck.Core.Services.DuplicateFileDetector;

/// <summary>
/// 重複ファイルの見つけ方
/// </summary>
public enum DuplicateDetectionMode {
	/// <summary>
	/// ファイル全体のハッシュが一致するもの
	/// </summary>
	FullHash,

	/// <summary>
	/// 先頭 1MB のハッシュとファイルサイズが一致するもの
	/// </summary>
	PreHash,

	/// <summary>
	/// 見た目が似ている画像（知覚ハッシュの違いがしきい値以下のもの）
	/// </summary>
	Similar,
}